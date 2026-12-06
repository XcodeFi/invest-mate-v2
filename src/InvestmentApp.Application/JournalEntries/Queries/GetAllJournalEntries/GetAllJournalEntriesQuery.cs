using InvestmentApp.Application.JournalEntries.Queries.GetJournalEntriesBySymbol;
using MediatR;

namespace InvestmentApp.Application.JournalEntries.Queries.GetAllJournalEntries;

/// <summary>
/// Nhật ký XUYÊN MÃ của người dùng (trang Nhật ký, agent). Query theo mã vẫn là
/// <see cref="GetJournalEntriesBySymbolQuery"/>; hai query tách nhau để hợp đồng cũ (symbol bắt buộc)
/// không đổi.
/// </summary>
public class GetAllJournalEntriesQuery : IRequest<List<JournalEntryDto>>
{
    public string UserId { get; set; } = null!;
    public DateTime? From { get; set; }
    public DateTime? To { get; set; }
}

public class GetAllJournalEntriesQueryHandler : IRequestHandler<GetAllJournalEntriesQuery, List<JournalEntryDto>>
{
    private readonly Application.Interfaces.IJournalEntryRepository _repository;

    public GetAllJournalEntriesQueryHandler(Application.Interfaces.IJournalEntryRepository repository)
    {
        _repository = repository;
    }

    public async Task<List<JournalEntryDto>> Handle(GetAllJournalEntriesQuery request, CancellationToken cancellationToken)
    {
        var entries = await _repository.GetByUserIdAsync(request.UserId, cancellationToken);

        // Repo đã lọc theo userId; lọc lại để ownership không phụ thuộc vào hợp đồng của repo.
        return entries
            .Where(e => e.UserId == request.UserId)
            .Where(e => !request.From.HasValue || e.Timestamp >= request.From.Value)
            .Where(e => !request.To.HasValue || e.Timestamp <= request.To.Value)
            .OrderByDescending(e => e.Timestamp)
            .Select(JournalEntryDto.From)
            .ToList();
    }
}
