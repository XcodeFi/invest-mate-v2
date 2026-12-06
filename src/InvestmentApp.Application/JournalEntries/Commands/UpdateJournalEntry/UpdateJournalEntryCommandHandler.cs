using InvestmentApp.Application.Interfaces;
using InvestmentApp.Application.JournalEntries.Commands;
using InvestmentApp.Domain.Entities;
using MediatR;

namespace InvestmentApp.Application.JournalEntries.Commands.UpdateJournalEntry;

public class UpdateJournalEntryCommandHandler : IRequestHandler<UpdateJournalEntryCommand, bool>
{
    private readonly IJournalEntryRepository _journalEntryRepository;

    public UpdateJournalEntryCommandHandler(IJournalEntryRepository journalEntryRepository)
    {
        _journalEntryRepository = journalEntryRepository;
    }

    public async Task<bool> Handle(UpdateJournalEntryCommand request, CancellationToken cancellationToken)
    {
        var entry = await _journalEntryRepository.GetByIdAsync(request.Id, cancellationToken);
        if (entry == null || entry.UserId != request.UserId)
            return false;

        JournalEntryType? entryType = null;
        if (!string.IsNullOrWhiteSpace(request.EntryType))
            entryType = Enum.Parse<JournalEntryType>(request.EntryType, ignoreCase: true);

        // Chỉ chuẩn hoá/chấm cảm xúc khi request ĐỔI nó; giá trị cũ không đổi (kể cả chuỗi tự do của dòng cũ,
        // chờ J2 chuẩn hoá) đi qua nguyên vẹn thay vì 400.
        string? emotionalState = null;
        if (request.EmotionalState != null && request.EmotionalState.Trim() != entry.EmotionalState)
        {
            if (!JournalEmotion.IsAllowed(request.EmotionalState))
                throw new FluentValidation.ValidationException(new[]
                {
                    new FluentValidation.Results.ValidationFailure(nameof(request.EmotionalState), JournalEmotion.Message)
                });
            emotionalState = JournalEmotion.Normalize(request.EmotionalState);
        }

        entry.Update(
            title: request.Title,
            content: request.Content,
            emotionalState: emotionalState,
            confidenceLevel: request.ConfidenceLevel,
            marketContext: request.MarketContext,
            tags: request.Tags,
            entryType: entryType);

        if (request.Rating.HasValue)
            entry.SetRating(request.Rating.Value);

        await _journalEntryRepository.UpdateAsync(entry, cancellationToken);
        return true;
    }
}
