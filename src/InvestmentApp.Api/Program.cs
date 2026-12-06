using System.Net;
using InvestmentApp.Api.Auth;
using InvestmentApp.Api.Configuration;
using InvestmentApp.Api.Controllers;
using InvestmentApp.Api.Middleware;
using InvestmentApp.Application.Interfaces;
using InvestmentApp.Application.Common.Interfaces;
using InvestmentApp.Application.CompanyDossiers.Gate;
using InvestmentApp.Application.Services;
using InvestmentApp.Domain.Entities;
using InvestmentApp.Infrastructure.Configuration;
using InvestmentApp.Infrastructure.Persistence;
using InvestmentApp.Infrastructure.Repositories;
using InvestmentApp.Infrastructure.Seed;
using InvestmentApp.Infrastructure.Services;
using InvestmentApp.Infrastructure.Services.Signals;
using FluentValidation;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.Google;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.CookiePolicy;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;
using MongoDB.Bson.Serialization;
using MongoDB.Bson.Serialization.Conventions;
using MongoDB.Driver;
using InvestmentApp.Api.Logging;
using Serilog;
using Serilog.Events;
using Swashbuckle.AspNetCore;
using System.IdentityModel.Tokens.Jwt;
using System.Text;

// Disable default JWT claim type mapping so "sub" stays as "sub"
JwtSecurityTokenHandler.DefaultInboundClaimTypeMap.Clear();

// Register MongoDB conventions before any class maps are created
var conventionPack = new ConventionPack
{
    new IgnoreExtraElementsConvention(true)
};
ConventionRegistry.Register("InvestmentAppConventions", conventionPack, _ => true);

// Explicitly register AggregateRoot class map so derived classes don't re-map Id to _id
if (!BsonClassMap.IsClassMapRegistered(typeof(AggregateRoot)))
{
    BsonClassMap.RegisterClassMap<AggregateRoot>(cm =>
    {
        cm.SetIsRootClass(true);
        cm.MapIdMember(x => x.Id)
          .SetSerializer(new MongoDB.Bson.Serialization.Serializers.StringSerializer(MongoDB.Bson.BsonType.String));
        cm.MapMember(x => x.Version);
        // DomainEvents intentionally not mapped
    });
}

var builder = WebApplication.CreateBuilder(args);

// Configure Serilog. Dùng overload có `services` để enricher lấy được IHttpContextAccessor —
// lambda này chạy sau Build() nên thứ tự đăng ký service ở dưới không ảnh hưởng.
builder.Host.UseSerilog((context, services, config) =>
{
    config.ReadFrom.Configuration(context.Configuration);

    var httpContextAccessor = services.GetRequiredService<IHttpContextAccessor>();
    config.Enrich.With(
        new UserIdEnricher(httpContextAccessor),
        new RequestPathEnricher(httpContextAccessor));

    ConfigureTelegramSink(config, context.Configuration);
});

// Lỗi của chính bộ ghi log không được biến mất — một bộ báo động hỏng mà im lặng
// còn tệ hơn không có bộ báo động nào.
Serilog.Debugging.SelfLog.Enable(Console.Error);

static void ConfigureTelegramSink(LoggerConfiguration config, IConfiguration configuration)
{
    var botToken = configuration["Telegram:BotToken"];
    var chatId = configuration["Telegram:ChatId"];

    // Phải kiểm CẢ placeholder chưa thay: appsettings.json giữ "{Telegram__BotToken}" theo quy
    // ước của dự án, mà chuỗi đó KHÔNG rỗng — chỉ kiểm IsNullOrWhiteSpace là sink vẫn đăng ký
    // rồi gọi Telegram bằng chính chuỗi placeholder làm token, hỏng mọi lần và không ai biết.
    if (!IsConfigured(botToken) || !IsConfigured(chatId))
    {
        Console.Error.WriteLine(
            "[STARTUP WARNING] Telegram:BotToken/ChatId chưa cấu hình — lỗi mức Error sẽ chỉ vào console và file, "
            + "không bắn về Telegram. Đặt env var Telegram__BotToken và Telegram__ChatId để bật.");
        return;
    }

    // Sink tự in mốc thời gian theo giờ CỦA MÁY. Máy dev ở +07 nên đọc đúng ngay, còn container
    // production chạy UTC sẽ hiện lệch 7 tiếng — đặt env var TZ=Asia/Ho_Chi_Minh khi deploy.
    // Cố ý không tự quy đổi trong code: làm thế thì Telegram một giờ, console và file một giờ
    // khác, và lúc đối chiếu sự cố thì hai nguồn không khớp nhau mới là thứ tốn thời gian nhất.
    config.WriteTo.Telegram(
        botToken: botToken!,
        chatId: chatId!,
        applicationName: "Invest Mate",
        batchSizeLimit: 5,
        period: TimeSpan.FromSeconds(10),
        restrictedToMinimumLevel: LogEventLevel.Error,
        includeStackTrace: true,
        failureCallback: ex => Console.Error.WriteLine($"[TELEGRAM SINK] {ex.Message}"));
}

static bool IsConfigured(string? value) =>
    !string.IsNullOrWhiteSpace(value) && !value.StartsWith('{');

// Add services to the container
builder.Services.AddControllers(options =>
    {
        // Bù đúng một lỗ mà SuppressModelStateInvalidFilter để lại: body không đọc được thì
        // tham số [FromBody] về null, action deref nó và trả 500 "Object reference not set".
        options.Filters.Add<InvestmentApp.Api.Filters.UnreadableBodyFilter>();
    })
    .AddJsonOptions(opts => ApiJsonConfig.Configure(opts.JsonSerializerOptions))
    .ConfigureApiBehaviorOptions(options =>
    {
        // Disable automatic 400 for model state errors.
        // Server-assigned properties (UserId, Id) are non-nullable in commands
        // but not sent from client — controllers set them from JWT/route params.
        // FluentValidation handles business validation via MediatR pipeline.
        options.SuppressModelStateInvalidFilter = true;
    });
builder.Services.AddEndpointsApiExplorer();

// Configure MongoDB
builder.Services.AddSingleton<IMongoClient>(sp =>
{
    var connectionString = builder.Configuration.GetConnectionString("MongoDb");
    return new MongoClient(connectionString);
});

builder.Services.AddScoped<IMongoDatabase>(sp =>
{
    var client = sp.GetRequiredService<IMongoClient>();
    var databaseName = builder.Configuration["MongoDb:DatabaseName"];
    return client.GetDatabase(databaseName);
});

// Configure MediatR - scans entire Application assembly for all handlers
var applicationAssembly =
    typeof(InvestmentApp.Application.Portfolios.Commands.CreatePortfolio.CreatePortfolioCommand).Assembly;
builder.Services.AddMediatR(cfg =>
{
    cfg.RegisterServicesFromAssembly(applicationAssembly);
    // Validators run in the pipeline (after controllers set server-side fields like UserId),
    // not at the MVC model-binding stage — hence no AddFluentValidationAutoValidation here.
    cfg.AddOpenBehavior(typeof(InvestmentApp.Application.Common.Behaviors.ValidationBehavior<,>));
});

// Configure FluentValidation - register all validators for the pipeline behavior above
builder.Services.AddValidatorsFromAssembly(applicationAssembly);

// Configure Repositories
builder.Services.AddScoped<IPortfolioRepository, PortfolioRepository>();
builder.Services.AddScoped<ITradeRepository, TradeRepository>();
builder.Services.AddScoped<IUserRepository, UserRepository>();
builder.Services.AddScoped<IStockPriceRepository, StockPriceRepository>();
builder.Services.AddScoped<IAdjustedPriceSeriesStore, AdjustedPriceSeriesStore>();
builder.Services.AddScoped<IScreenerSnapshotStore, ScreenerSnapshotStore>();   // bản lưu bền của bộ đệm sàng lọc (collection screener_snapshots)
builder.Services.AddScoped<IWarmupCallBudget, WarmupCallBudgetStore>();   // ngân sách gọi nguồn của việc lấy trước chuỗi giá, lưu bền theo ngày VN
builder.Services.AddScoped<IMarketIndexRepository, MarketIndexRepository>();
builder.Services.AddScoped<ICapitalFlowRepository, CapitalFlowRepository>();
builder.Services.AddScoped<ICorporateActionRepository, CorporateActionRepository>();
builder.Services.AddScoped<IPortfolioSnapshotRepository, PortfolioSnapshotRepository>();
builder.Services.AddScoped<IRiskProfileRepository, RiskProfileRepository>();
builder.Services.AddScoped<ICompanyDossierRepository, CompanyDossierRepository>();
builder.Services.AddScoped<ICompanyDossierGate, CompanyDossierGate>();
builder.Services.AddScoped<IStopLossTargetRepository, StopLossTargetRepository>();
builder.Services.AddScoped<IStrategyRepository, StrategyRepository>();
builder.Services.AddScoped<ITradeJournalRepository, TradeJournalRepository>();
builder.Services.AddScoped<IAlertRuleRepository, AlertRuleRepository>();
builder.Services.AddScoped<IAlertHistoryRepository, AlertHistoryRepository>();
builder.Services.AddScoped<IExchangeRateRepository, ExchangeRateRepository>();
builder.Services.AddScoped<IBacktestRepository, BacktestRepository>();
builder.Services.AddScoped<ITradePlanRepository, TradePlanRepository>();
builder.Services.AddScoped<IDailyRoutineRepository, DailyRoutineRepository>();
builder.Services.AddScoped<IRoutineTemplateRepository, RoutineTemplateRepository>();
builder.Services.AddScoped<IWatchlistRepository, WatchlistRepository>();
builder.Services.AddScoped<IJournalEntryRepository, JournalEntryRepository>();
builder.Services.AddScoped<IMarketEventRepository, MarketEventRepository>();
builder.Services.AddScoped<IScenarioTemplateRepository, ScenarioTemplateRepository>();
builder.Services.AddScoped<IImpersonationAuditRepository, ImpersonationAuditRepository>();
builder.Services.AddScoped<IFinancialProfileRepository, FinancialProfileRepository>();
builder.Services.AddScoped<IApiKeyRepository, ApiKeyRepository>();
builder.Services.AddScoped<IMoodCheckInRepository, MoodCheckInRepository>();
builder.Services.AddScoped<InvestmentApp.Application.Lessons.ILessonProgressRepository, LessonProgressRepository>();
// Danh mục bài học nhúng: nạp một lần, hỏng thì nổ lúc khởi động (ADR-0030).
builder.Services.AddSingleton<InvestmentApp.Application.Lessons.ILessonCatalog>(new InvestmentApp.Infrastructure.Lessons.LessonCatalog());
builder.Services.AddScoped<IMarketClosureRepository, MarketClosureRepository>();

// Configure Services
builder.Services.AddScoped<IApiKeyTokenService, ApiKeyTokenService>();
builder.Services.AddScoped<IAuditService, AuditService>();
builder.Services.AddScoped<IJwtService, JwtService>();
builder.Services.AddScoped<IStockPriceService, StockPriceService>();
builder.Services.AddScoped<IPnLService, PnLService>();
// In-memory cache for market data
builder.Services.AddMemoryCache();
builder.Services.Configure<InvestmentApp.Infrastructure.Services.Hmoney.MarketDataProviderOptions>(
    builder.Configuration.GetSection("MarketDataProvider"));

// 24hmoney.vn market data provider (BaseUrl + timeout from appsettings.json)
var mdpConfig = builder.Configuration.GetSection("MarketDataProvider");
builder.Services.AddHttpClient<InvestmentApp.Infrastructure.Services.Hmoney.HmoneyMarketDataProvider>(client =>
{
    client.BaseAddress = new Uri(mdpConfig["BaseUrl"]!);
    client.DefaultRequestHeaders.Add("Accept", "application/json");
    client.Timeout = TimeSpan.FromSeconds(mdpConfig.GetValue<int>("TimeoutSeconds", 15));
});
builder.Services.AddScoped<IMarketDataProvider>(sp =>
    sp.GetRequiredService<InvestmentApp.Infrastructure.Services.Hmoney.HmoneyMarketDataProvider>());
builder.Services.AddScoped<IStockInfoProvider>(sp =>
    sp.GetRequiredService<InvestmentApp.Infrastructure.Services.Hmoney.HmoneyMarketDataProvider>());
builder.Services.AddScoped<IAdjustedSeriesWarmer>(sp =>
    sp.GetRequiredService<InvestmentApp.Infrastructure.Services.Hmoney.HmoneyMarketDataProvider>());
builder.Services.Configure<SignalWarmupOptions>(builder.Configuration.GetSection(SignalWarmupOptions.SectionName));
builder.Services.AddScoped<IDailyFlowStore, DailyFlowStore>();   // dòng tiền khối ngoại/tự doanh/thoả thuận theo ngày (collection daily_flow_series, ADR-0023)
builder.Services.AddScoped<IFlowCallBudget, FlowCallBudgetStore>();
builder.Services.AddScoped<IFlowFailureMarks, FlowFailureMarkStore>();
builder.Services.AddScoped<IFlowSymbolInterest, FlowSymbolInterestStore>();   // mối quan tâm tới mã (xem/yêu cầu) để theo dõi dòng tiền theo tầng, collection flow_symbol_interest
builder.Services.AddScoped<IFlowTrackedSymbols, InvestmentApp.Infrastructure.Services.Flow.FlowTrackedSymbols>();
builder.Services.Configure<InvestmentApp.Infrastructure.Services.Flow.DailyFlowOptions>(builder.Configuration.GetSection(InvestmentApp.Infrastructure.Services.Flow.DailyFlowOptions.SectionName));
builder.Services.AddHttpClient<IDailyFlowSource, InvestmentApp.Infrastructure.Services.Flow.CafefDailyFlowSource>(client =>
{
    // Địa chỉ gốc từ cấu hình (placeholder trong appsettings); thiếu hoặc chưa thay thì nguồn tắt, không phải lỗi khởi động. Lý do cụ thể được log một lần lúc khởi động.
    if (InvestmentApp.Infrastructure.Services.Flow.CafefSourceConfig.TryResolveBaseAddress(builder.Configuration["ExternalApis:Cafef:BaseUrl"], out var uri, out _)) client.BaseAddress = uri;
    client.Timeout = TimeSpan.FromSeconds(builder.Configuration.GetValue("ExternalApis:Cafef:TimeoutSeconds", 15));
});
builder.Services.AddScoped<IDailyFlowWarmup, InvestmentApp.Infrastructure.Services.Flow.DailyFlowWarmup>();   // làm mới qua job dòng tiền riêng (sau 15:30 mọi mã đến hạn; trước 15:30 chỉ lấy ngược mã được yêu cầu) (/internal/jobs/daily-flow), tắt bằng DailyFlow__Enabled=false
builder.Services.AddScoped<ISignalSeriesWarmup, SignalSeriesWarmup>();   // lấy trước chuỗi giá VN30 qua job prices (S3), tắt bằng SignalWarmup__Enabled=false
builder.Services.AddScoped<ISnapshotService, SnapshotService>();
builder.Services.AddScoped<ICashFlowAdjustedReturnService, CashFlowAdjustedReturnService>();
builder.Services.AddScoped<IRiskCalculationService, RiskCalculationService>();
builder.Services.AddScoped<IVolatilityBudgetService, VolatilityBudgetService>();
builder.Services.AddSingleton<IPositionSizingService, PositionSizingService>();
builder.Services.AddScoped<ICurrencyService, CurrencyService>();
builder.Services.AddScoped<IPriceSnapshotJobService, PriceSnapshotJobService>();
builder.Services.AddScoped<BacktestEngine>();
builder.Services.AddScoped<ITechnicalIndicatorService, TechnicalIndicatorService>();
builder.Services.AddScoped<ISignalBaseRateService, SignalBaseRateService>();   // tỉ lệ nền VN30 gộp từ chuỗi giá đã lưu (S3)
builder.Services.AddScoped<ISignalSetupService, SignalSetupService>();   // setup Pullback + lịch sử trên từng mã (S1)
builder.Services.AddScoped<InvestmentApp.Application.Common.Interfaces.IBehavioralAnalysisService, BehavioralAnalysisService>();
builder.Services.AddScoped<InvestmentApp.Application.Common.Interfaces.IScenarioConsultantService, ScenarioConsultantService>();
builder.Services.AddScoped<InvestmentApp.Application.Common.Interfaces.ICampaignReviewService, CampaignReviewService>();

// Vietstock event crawl provider
builder.Services.AddHttpClient<InvestmentApp.Infrastructure.Services.Vietstock.VietstockEventProvider>(client =>
{
    client.BaseAddress = new Uri("https://finance.vietstock.vn");
    client.DefaultRequestHeaders.Add("Accept", "text/html,application/json");
    client.DefaultRequestHeaders.Add("User-Agent", "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/136.0.0.0 Safari/537.36");
    client.Timeout = TimeSpan.FromSeconds(30);
}).ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler
{
    CookieContainer = new CookieContainer(),
    UseCookies = true
});
builder.Services.AddScoped<InvestmentApp.Application.Common.Interfaces.IVietstockEventProvider>(sp =>
    sp.GetRequiredService<InvestmentApp.Infrastructure.Services.Vietstock.VietstockEventProvider>());

// TCBS fundamental data provider — disabled (API down since 2026-03).
// Code kept in Infrastructure/Services/Tcbs/ as fallback if 24hmoney becomes unavailable.
// To re-enable: uncomment the block below and remove the no-op registration.
// var externalApis = builder.Configuration.GetSection("ExternalApis");
// builder.Services.AddHttpClient<InvestmentApp.Infrastructure.Services.Tcbs.TcbsFundamentalDataProvider>(client =>
// {
//     client.BaseAddress = new Uri(externalApis["Tcbs:BaseUrl"]!);
//     client.DefaultRequestHeaders.Add("Accept", "application/json");
//     client.Timeout = TimeSpan.FromSeconds(externalApis.GetValue("Tcbs:TimeoutSeconds", 15));
// });
// builder.Services.AddScoped<IFundamentalDataProvider>(sp =>
//     sp.GetRequiredService<InvestmentApp.Infrastructure.Services.Tcbs.TcbsFundamentalDataProvider>());

// No-op fallback — satisfies DI for AiAssistantService._fundamentalProvider
builder.Services.AddScoped<IFundamentalDataProvider, InvestmentApp.Infrastructure.Services.NoOpFundamentalDataProvider>();

// Sàng lọc cổ phiếu toàn thị trường (ADR-0020): technical-filter của 24hmoney (cùng BaseUrl, không thêm header) + danh sách JSON công khai của HOSE.
// Bộ nhớ đệm và bản tốt gần nhất nằm trong ScreenerStateStore (singleton); service và nguồn dùng theo từng yêu cầu.
builder.Services.AddOptions<InvestmentApp.Infrastructure.Services.Screener.ScreenerOptions>().Bind(builder.Configuration.GetSection("Screener"));
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<InvestmentApp.Infrastructure.Services.Screener.ScreenerStateStore>();
builder.Services.AddHttpClient<InvestmentApp.Application.Interfaces.IScreenerDataSource, InvestmentApp.Infrastructure.Services.Screener.HmoneyScreenerDataSource>(client =>
{
    client.BaseAddress = new Uri(mdpConfig["BaseUrl"]!);
    client.DefaultRequestHeaders.Add("Accept", "application/json");
    client.Timeout = TimeSpan.FromSeconds(mdpConfig.GetValue<int>("TimeoutSeconds", 15));
});
builder.Services.AddScoped<InvestmentApp.Application.Interfaces.IMarketScreenerService, InvestmentApp.Infrastructure.Services.Screener.MarketScreenerService>();
builder.Services.AddScoped<InvestmentApp.Application.Interfaces.IMarketContextService, InvestmentApp.Infrastructure.Services.Screener.MarketContextService>();

// Bức tranh đắt/rẻ (ADR-0024): so nhóm ngành từ kho sàng lọc đang có trong bộ nhớ + LNST/doanh thu theo quý (24hmoney view=2, cùng BaseUrl, không thêm header),
// lưu bền ở symbol_income_quarters, chỉ lấy cho đúng mã được hỏi.
builder.Services.AddScoped<InvestmentApp.Application.Interfaces.ISymbolIncomeStore, InvestmentApp.Infrastructure.Repositories.SymbolIncomeStore>();
builder.Services.AddHttpClient<InvestmentApp.Application.Interfaces.IIncomeHistorySource, InvestmentApp.Infrastructure.Services.Valuation.HmoneyIncomeHistorySource>(client =>
{
    client.BaseAddress = new Uri(mdpConfig["BaseUrl"]!);
    client.DefaultRequestHeaders.Add("Accept", "application/json");
    client.Timeout = TimeSpan.FromSeconds(mdpConfig.GetValue<int>("TimeoutSeconds", 15));
});
builder.Services.AddScoped<InvestmentApp.Application.Interfaces.IValuationPictureService, InvestmentApp.Infrastructure.Services.Valuation.ValuationPictureService>();

// 24hmoney comprehensive data provider (for AI comprehensive analysis)
builder.Services.AddHttpClient<InvestmentApp.Infrastructure.Services.Hmoney.HmoneyComprehensiveDataProvider>(client =>
{
    client.BaseAddress = new Uri(mdpConfig["BaseUrl"]!);
    client.DefaultRequestHeaders.Add("Accept", "application/json");
    client.Timeout = TimeSpan.FromSeconds(mdpConfig.GetValue<int>("TimeoutSeconds", 15));
});
builder.Services.AddScoped<IComprehensiveStockDataProvider>(sp =>
    sp.GetRequiredService<InvestmentApp.Infrastructure.Services.Hmoney.HmoneyComprehensiveDataProvider>());

// Sổ sức khoẻ provider (ADR-0027): đếm theo mã phân biệt trong cửa sổ, SINGLETON vì giữ trạng thái trong bộ nhớ. Kênh cảnh báo mặc định là log mức Error;
// kênh khác (Telegram) chỉ là thêm một bản cài IOpsAlertChannel và đổi dòng đăng ký này.
builder.Services.Configure<InvestmentApp.Infrastructure.Services.ProviderHealth.ProviderHealthOptions>(builder.Configuration.GetSection("ProviderHealth"));
builder.Services.AddSingleton<IOpsAlertChannel, InvestmentApp.Infrastructure.Services.ProviderHealth.LogOpsAlertChannel>();
builder.Services.AddSingleton<IProviderHealthTracker, InvestmentApp.Infrastructure.Services.ProviderHealth.ProviderHealthTracker>();

// 24hmoney gold price provider (HTML scrape, cache 5 phút default)
builder.Services.Configure<InvestmentApp.Infrastructure.Services.Hmoney.GoldPriceProviderOptions>(
    builder.Configuration.GetSection("GoldPriceProvider"));
var goldConfig = builder.Configuration.GetSection("GoldPriceProvider");
builder.Services.AddHttpClient<InvestmentApp.Infrastructure.Services.Hmoney.HmoneyGoldPriceProvider>(client =>
{
    client.DefaultRequestHeaders.Add("Accept", "text/html,application/xhtml+xml");
    client.DefaultRequestHeaders.Add("User-Agent", "Mozilla/5.0 (compatible; invest-mate-gold-crawler)");
    client.Timeout = TimeSpan.FromSeconds(goldConfig.GetValue<int>("TimeoutSeconds", 30));
});
builder.Services.AddScoped<InvestmentApp.Application.Common.Interfaces.IGoldPriceProvider>(sp =>
    sp.GetRequiredService<InvestmentApp.Infrastructure.Services.Hmoney.HmoneyGoldPriceProvider>());
// Note: IFinancialProfileRepository registered up in the Repositories block (line ~124)

// 24hmoney bank interest rate provider (HTML scrape, cache 6h fresh + 24h stale)
builder.Services.Configure<InvestmentApp.Infrastructure.Services.Hmoney.BankRateProviderOptions>(
    builder.Configuration.GetSection("BankRateProvider"));
var bankRateConfig = builder.Configuration.GetSection("BankRateProvider");
// Env-var placeholder guard (pattern from GoldPriceProvider): warn loudly if BankRateProvider__PageUrl unset.
var bankRatePageUrl = bankRateConfig.GetValue<string>("PageUrl");
if (string.IsNullOrWhiteSpace(bankRatePageUrl) || bankRatePageUrl.Contains('{'))
{
    Console.Error.WriteLine($"[STARTUP WARNING] BankRateProvider:PageUrl is unset or placeholder (\"{bankRatePageUrl}\") — /vs-savings feature will 500 until BankRateProvider__PageUrl env var is configured.");
}
builder.Services.AddHttpClient<InvestmentApp.Infrastructure.Services.Hmoney.HmoneyBankRateProvider>(client =>
{
    client.DefaultRequestHeaders.Add("Accept", "text/html,application/xhtml+xml");
    client.DefaultRequestHeaders.Add("User-Agent",
        bankRateConfig.GetValue<string>("UserAgent", "invest-mate-bank-rate-crawler/1.0"));
    client.Timeout = TimeSpan.FromSeconds(bankRateConfig.GetValue<int>("TimeoutSeconds", 30));
});
builder.Services.AddScoped<InvestmentApp.Application.Common.Interfaces.IBankRateProvider>(sp =>
    sp.GetRequiredService<InvestmentApp.Infrastructure.Services.Hmoney.HmoneyBankRateProvider>());

// Hypothetical savings return calculator (pure math, no HTTP)
builder.Services.AddScoped<
    InvestmentApp.Application.Common.Interfaces.IHypotheticalSavingsReturnService,
    InvestmentApp.Infrastructure.Services.HypotheticalSavingsReturnService>();

// Chu kỳ thanh toán. Thiếu section "Settlement" thì Bind không ghi gì lên object nên
// giữ nguyên T+2 từ initializer của SettlementOptions.Sessions. ValidateOnStart để một
// giá trị vô nghĩa (âm, hoặc quá 10 phiên) chết ngay lúc khởi động chứ không đợi tới
// request đầu tiên rồi hiện ra dưới dạng một con số tiền sai.
builder.Services.AddOptions<InvestmentApp.Application.Common.SettlementOptions>()
    .Bind(builder.Configuration.GetSection(InvestmentApp.Application.Common.SettlementOptions.SectionName))
    .ValidateDataAnnotations()
    .ValidateOnStart();

// Configure Trading Fees
builder.Services.Configure<TradingFeesConfig>(builder.Configuration.GetSection("TradingFees"));
builder.Services.AddScoped<IFeeConfiguration, FeeConfiguration>();
builder.Services.AddScoped<IFeeCalculationService, FeeCalculationService>();
builder.Services.AddScoped<InvestmentApp.Application.TradePlans.Services.PlanSnapshotCapture>();   // chụp MoodAtReady/KellyAtLock trước lần khớp đầu (FIFO #23 P1a, ADR-0025)
builder.Services.AddScoped<InvestmentApp.Application.TradePlans.Services.PlanFillChain>();   // một chuỗi ghi lệnh khớp vào kế hoạch cho mọi đường (FIFO #35 E1)
builder.Services.AddScoped<IPerformanceMetricsService, PerformanceMetricsService>();
builder.Services.AddScoped<IStrategyPerformanceService, StrategyPerformanceService>();
builder.Services.AddScoped<IAlertEvaluationService, AlertEvaluationService>();
builder.Services.AddScoped<IAlertRuleRunner, AlertRuleRunner>();   // chạy cảnh báo của người dùng sau mỗi lần job giá (FIFO #25 PR-A)
builder.Services.AddScoped<IScenarioEvaluationService, ScenarioEvaluationService>();
builder.Services.AddScoped<IScenarioAdvisoryService, ScenarioAdvisoryService>();
builder.Services.AddScoped<InvestmentApp.Application.Discipline.Services.IDisciplineScoreCalculator, DisciplineScoreCalculator>();
builder.Services.AddTransient<SeedDataService>();
builder.Services.AddHostedService<AdminBootstrapHostedService>();

// In-process backtest queue (replaces polling-based BacktestJob in Worker).
// Singleton registered as both the queue interface (for command handlers to enqueue) and
// the BackgroundService that drains it.
builder.Services.AddSingleton<InvestmentApp.Api.Services.BacktestQueueService>();
builder.Services.AddSingleton<IBacktestQueue>(sp =>
    sp.GetRequiredService<InvestmentApp.Api.Services.BacktestQueueService>());
builder.Services.AddHostedService(sp =>
    sp.GetRequiredService<InvestmentApp.Api.Services.BacktestQueueService>());

// AI Services
var externalApis = builder.Configuration.GetSection("ExternalApis");
builder.Services.AddScoped<IAiSettingsRepository, AiSettingsRepository>();
builder.Services.AddScoped<IAiKeyEncryptionService, AiKeyEncryptionService>();
builder.Services.AddHttpClient<ClaudeApiService>(client =>
{
    client.BaseAddress = new Uri(externalApis["Anthropic:BaseUrl"]!);
    client.DefaultRequestHeaders.Add("anthropic-version", "2023-06-01");
    client.Timeout = TimeSpan.FromMinutes(5);
});
builder.Services.AddHttpClient<GeminiApiService>(client =>
{
    client.BaseAddress = new Uri(externalApis["Google:BaseUrl"]!);
    client.Timeout = TimeSpan.FromMinutes(5);
});
builder.Services.AddScoped<IAiChatServiceFactory, AiChatServiceFactory>();
builder.Services.AddScoped<IAiAssistantService, AiAssistantService>();

// Configure Data Protection — persist keys to MongoDB so they survive Cloud Run restarts/deploys
var dpMongoClient = new MongoClient(builder.Configuration.GetConnectionString("MongoDb"));
var dpMongoDb = dpMongoClient.GetDatabase(builder.Configuration["MongoDb:DatabaseName"] ?? "InvestmentApp");
var mongoXmlRepository = new InvestmentApp.Infrastructure.Services.MongoDbXmlRepository(dpMongoDb);
builder.Services.AddDataProtection()
    .SetApplicationName("InvestmentApp");
// PostConfigure runs AFTER all Configure<T> registrations, ensuring it overrides the default FileSystem repo
builder.Services.PostConfigure<Microsoft.AspNetCore.DataProtection.KeyManagement.KeyManagementOptions>(options =>
{
    options.XmlRepository = mongoXmlRepository;
});

// Configure Authentication & Authorization
var isDevelopment = builder.Environment.IsDevelopment();
var cookieSecurePolicy = isDevelopment ? CookieSecurePolicy.None : CookieSecurePolicy.Always;
var cookieSameSite = isDevelopment ? SameSiteMode.Lax : SameSiteMode.None;

builder.Services.AddAuthentication(options =>
{
    options.DefaultScheme = CookieAuthenticationDefaults.AuthenticationScheme;
    options.DefaultChallengeScheme = GoogleDefaults.AuthenticationScheme;
})
.AddCookie(options =>
{
    options.Cookie.SameSite = cookieSameSite;
    options.Cookie.SecurePolicy = cookieSecurePolicy;
    options.Cookie.HttpOnly = true;
})
.AddGoogle(options =>
{
    options.ClientId = builder.Configuration["GoogleOAuth:ClientId"]!;
    options.ClientSecret = builder.Configuration["GoogleOAuth:ClientSecret"]!;
    options.CallbackPath = "/api/v1/auth/google/callback";

    options.Scope.Add("profile");
    options.Scope.Add("email");

    options.SaveTokens = true;

    options.CorrelationCookie.SameSite = cookieSameSite;
    options.CorrelationCookie.SecurePolicy = cookieSecurePolicy;

    // Bug B (audit 2026-04-26): without this handler, middleware-level OAuth failures
    // (correlation cookie missing, state mismatch, token-exchange rejection, etc.)
    // produce a 500 with no app log because the controller's try-catch never runs.
    options.Events.OnRemoteFailure = ctx =>
    {
        var logger = ctx.HttpContext.RequestServices
            .GetRequiredService<ILogger<Program>>();
        return OAuthEventLogger.HandleRemoteFailureAsync(ctx, logger);
    };
})
.AddJwtBearer(options =>
{
    options.MapInboundClaims = false;
    var jwtKey = builder.Configuration["Jwt:Key"]!;
    options.TokenValidationParameters = new TokenValidationParameters
    {
        ValidateIssuer = true,
        ValidateAudience = true,
        ValidateLifetime = true,
        ValidateIssuerSigningKey = true,
        ValidIssuer = builder.Configuration["Jwt:Issuer"],
        ValidAudience = builder.Configuration["Jwt:Audience"],
        IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey))
    };
})
.AddGcpOidc(builder.Configuration)
.AddApiKey();

// Allowlist for Cloud Scheduler service accounts that can call /internal/jobs/*
builder.Services.AddSingleton(new SchedulerEmailAllowlist(
    builder.Configuration["Jobs:AllowedSchedulerSAs"]));

// MCP server — expose the agent surface as schema-typed tools over streamable HTTP.
// Stateless: no cross-instance session state (survives Cloud Run multi-instance scaling).
builder.Services.AddHttpContextAccessor();
builder.Services.AddMcpServer(InvestmentApp.Api.Mcp.McpErrorTranslator.Configure)
    .WithHttpTransport(options => options.Stateless = true)
    .WithToolsFromAssembly();   // scans [McpServerToolType] classes in this assembly

builder.Services.ConfigureApplicationCookie(options =>
{
    options.Cookie.SameSite = cookieSameSite;
    options.Cookie.SecurePolicy = cookieSecurePolicy;
    options.Cookie.HttpOnly = true;
    options.Cookie.Name = ".AspNetCore.Cookies";
    options.ExpireTimeSpan = TimeSpan.FromMinutes(5);
    options.SlidingExpiration = true;
});

builder.Services.AddAuthorization(options => options.AddGcpSchedulerPolicy());

// Configure Swagger
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new OpenApiInfo { Title = "Investment App API", Version = "v1" });

    // Use fully qualified type names to avoid schema ID conflicts
    c.CustomSchemaIds(type => type.FullName);

    // Add JWT Bearer token support
    c.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Description = "JWT Authorization header using the Bearer scheme. Example: \"Authorization: Bearer {token}\"",
        Name = "Authorization",
        In = ParameterLocation.Header,
        Type = SecuritySchemeType.ApiKey,
        Scheme = "Bearer"
    });

    c.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        {
            new OpenApiSecurityScheme
            {
                Reference = new OpenApiReference
                {
                    Type = ReferenceType.SecurityScheme,
                    Id = "Bearer"
                }
            },
            Array.Empty<string>()
        }
    });
});

// Configure CORS
var corsOrigins = (builder.Configuration["CorsOrigins"] ?? "")
    .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowAll", policy =>
    {
        policy.WithOrigins(corsOrigins)
              .AllowCredentials()
              .AllowAnyHeader()
              .AllowAnyMethod();
    });
});

var app = builder.Build();
app.Logger.LogInformation("{Message}", InvestmentApp.Infrastructure.Services.Flow.CafefSourceConfig.Describe(builder.Configuration["ExternalApis:Cafef:BaseUrl"]));

// Seed template data on startup
using (var scope = app.Services.CreateScope())
{
    var seedService = scope.ServiceProvider.GetRequiredService<SeedDataService>();
    await seedService.SeedAllAsync();
}

// Configure the HTTP request pipeline
// Note: ForwardedHeaders handled via ASPNETCORE_FORWARDEDHEADERS_ENABLED env var on Cloud Run

if (!app.Environment.IsDevelopment())
{
    app.UseHttpsRedirection();
}

var enableSwagger = app.Configuration.GetValue<bool>("EnableSwagger", app.Environment.IsDevelopment());
if (enableSwagger)
{
    app.UseSwagger();
    app.UseSwaggerUI();
}
app.UseCookiePolicy(new CookiePolicyOptions
{
    MinimumSameSitePolicy = app.Environment.IsDevelopment() ? SameSiteMode.Lax : SameSiteMode.None,
    Secure = app.Environment.IsDevelopment() ? CookieSecurePolicy.SameAsRequest : CookieSecurePolicy.Always
});
app.UseCors("AllowAll");

// Add custom middleware
app.UseMiddleware<ExceptionMiddleware>();
app.UseMiddleware<CorrelationIdMiddleware>();

app.UseAuthentication();
app.UseMiddleware<ImpersonationValidationMiddleware>();
app.UseAuthorization();

app.MapControllers();

// MCP endpoint behind the ApiKey scheme (per-user key = UserId via "sub" claim).
app.MapMcp("/mcp")
    .RequireAuthorization(new Microsoft.AspNetCore.Authorization.AuthorizeAttribute
    {
        AuthenticationSchemes = InvestmentApp.Api.Auth.ApiKeyAuthenticationDefaults.Scheme
    });

// Health check endpoints
var appVersionEnv = Environment.GetEnvironmentVariable("APP_VERSION");
var appVersion = string.IsNullOrWhiteSpace(appVersionEnv) ? "dev" : appVersionEnv;

app.MapGet("/health", async (IMongoClient mongo) =>
{
    try
    {
        await mongo.GetDatabase("admin").RunCommandAsync<MongoDB.Bson.BsonDocument>(
            new MongoDB.Bson.BsonDocument("ping", 1));
        return Results.Ok(new { status = "healthy", db = "connected", version = appVersion, timestamp = DateTime.UtcNow });
    }
    catch (Exception ex)
    {
        return Results.Json(
            new { status = "unhealthy", db = "disconnected", error = ex.Message, version = appVersion, timestamp = DateTime.UtcNow },
            statusCode: 503);
    }
});

app.MapGet("/health/live", () => Results.Ok(new { status = "alive", version = appVersion, timestamp = DateTime.UtcNow }));
app.MapGet("/health/ready", async (IMongoClient mongo) =>
{
    try
    {
        await mongo.GetDatabase("admin").RunCommandAsync<MongoDB.Bson.BsonDocument>(
            new MongoDB.Bson.BsonDocument("ping", 1));
        return Results.Ok(new { status = "ready", version = appVersion, timestamp = DateTime.UtcNow });
    }
    catch
    {
        return Results.Json(new { status = "not ready", version = appVersion, timestamp = DateTime.UtcNow }, statusCode: 503);
    }
});

app.Run();

// Exposed for WebApplicationFactory<Program> in integration tests.
public partial class Program;
