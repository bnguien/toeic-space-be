using ToeicSpace.Assessment.Application.Common.Content;
using ToeicSpace.Assessment.Domain.Rules;

namespace ToeicSpace.Assessment.Application.Common.Validation;

public sealed class PassageContentValidator : AbstractValidator<IPassageContent>
{
    public PassageContentValidator()
    {
        RuleFor(passage => passage.Part)
            .IsInEnum()
            .Must(ToeicPartRules.AllowsPassage)
            .WithMessage("Passages are only used by Part 3, 4, 6 and 7.");

        RuleFor(passage => passage)
            .Must(passage => TranslatedText.PassageText(passage.Content) != null || !string.IsNullOrWhiteSpace(passage.ImageUrl))
            .When(passage => ToeicPartRules.GetSection(passage.Part) == ToeicSection.Reading)
            .WithName("Content")
            .WithMessage("Part 6 and 7 passages need text content or an image.");

        RuleFor(passage => passage.PassageType)
            .MaximumLength(100);

        RuleFor(passage => passage.Title)
            .MaximumLength(500);

        RuleFor(passage => passage.AudioUrl)
            .MustBeOptionalHttpUrl();

        RuleFor(passage => passage.ImageUrl)
            .MustBeOptionalHttpUrls();

        RuleFor(passage => passage.OrderIndex)
            .GreaterThanOrEqualTo(0);

        RuleFor(passage => passage.Title).MustBeSafeRichText();
        RuleFor(passage => passage.Content).MustBeSafeRichText();
        RuleFor(passage => passage.ContentTranslation).MustBeSafeRichText();
        RuleFor(passage => passage.Content)
            .Must(value => !TranslatedText.HasPassageSeparator(value))
            .When(passage => !string.IsNullOrWhiteSpace(passage.ContentTranslation))
            .WithMessage("Provide the passage translation only once.");
        RuleFor(passage => passage.Transcript).MustBeSafeRichText();
    }

    public static void ApplyContent(
        ToeicPassage passage,
        IPassageContent content)
    {
        passage.TestId = content.TestId;
        passage.Part = content.Part;
        passage.PassageType = TextNormalizer.NullIfEmpty(content.PassageType);
        passage.Title = TextNormalizer.NullIfEmpty(content.Title);
        passage.Content = TranslatedText.CombinePassage(content.Content, content.ContentTranslation, passage.Content);
        passage.AudioUrl = TextNormalizer.NullIfEmpty(content.AudioUrl);
        passage.ImageUrl = TextNormalizer.NullIfEmpty(content.ImageUrl);
        passage.Transcript = TextNormalizer.NullIfEmpty(content.Transcript);
        passage.OrderIndex = content.OrderIndex;
    }
}
