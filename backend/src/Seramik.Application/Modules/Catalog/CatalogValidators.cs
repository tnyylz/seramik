using FluentValidation;

namespace Seramik.Application.Modules.Catalog;

public sealed class ProductQueryParametersValidator : AbstractValidator<ProductQueryParameters>
{
    private static readonly string[] AllowedLocales = ["tr", "en"];
    private static readonly string[] AllowedSorts = ["sort_order", "newest", "price_asc", "price_desc"];

    public ProductQueryParametersValidator()
    {
        RuleFor(x => x.Locale).Must(l => AllowedLocales.Contains(l.ToLowerInvariant()))
            .WithMessage("Locale yalnızca 'tr' veya 'en' olabilir.");
        RuleFor(x => x.Page).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 60);
        RuleFor(x => x.Sort)
            .Must(s => string.IsNullOrEmpty(s) || AllowedSorts.Contains(s.ToLowerInvariant()))
            .WithMessage("Geçersiz sıralama parametresi.");
    }
}

public sealed class TranslationInputValidator : AbstractValidator<TranslationInputDto>
{
    public TranslationInputValidator()
    {
        RuleFor(x => x.Locale).NotEmpty().Must(l => l is "tr" or "en")
            .WithMessage("Dil kodu 'tr' veya 'en' olmalıdır.");
        RuleFor(x => x.Name).NotEmpty().MaximumLength(250);
        RuleFor(x => x.Slug).NotEmpty().MaximumLength(300)
            .Matches("^[a-z0-9]+(?:-[a-z0-9]+)*$")
            .WithMessage("Slug yalnızca küçük harf, rakam ve tire içerebilir.");
        RuleFor(x => x.MetaTitle).MaximumLength(300);
        RuleFor(x => x.MetaDescription).MaximumLength(500);
    }
}

public sealed class UpsertCategoryRequestValidator : AbstractValidator<UpsertCategoryRequest>
{
    public UpsertCategoryRequestValidator()
    {
        RuleFor(x => x.Translations).NotEmpty()
            .Must(t => t.Any(x => x.Locale == "tr"))
            .WithMessage("Türkçe ('tr') çevirisi zorunludur.");
        RuleForEach(x => x.Translations).SetValidator(new TranslationInputValidator());
    }
}

public sealed class UpsertProductRequestValidator : AbstractValidator<UpsertProductRequest>
{
    public UpsertProductRequestValidator()
    {
        RuleFor(x => x.CategoryId).NotEmpty();
        RuleFor(x => x.BasePrice).GreaterThanOrEqualTo(0);
        RuleFor(x => x.Currency).NotEmpty().Length(3).Equal("TRY");
        RuleFor(x => x.InitialStockOnHand).GreaterThanOrEqualTo(0);
        RuleFor(x => x.EstimatedProductionDays)
            .GreaterThan(0)
            .When(x => x.PreOrderEnabled || x.EstimatedProductionDays.HasValue);
        RuleFor(x => x.Translations).NotEmpty()
            .Must(t => t.Any(x => x.Locale == "tr"))
            .WithMessage("Türkçe ('tr') çevirisi zorunludur.");
        RuleForEach(x => x.Translations).SetValidator(new TranslationInputValidator());
    }
}

public sealed class UpsertVariantRequestValidator : AbstractValidator<UpsertVariantRequest>
{
    public UpsertVariantRequestValidator()
    {
        RuleFor(x => x.Sku).NotEmpty().MaximumLength(100);
        RuleFor(x => x.OptionName).NotEmpty().MaximumLength(100);
        RuleFor(x => x.OptionValue).NotEmpty().MaximumLength(100);
        RuleFor(x => x.Price).GreaterThanOrEqualTo(0);
        RuleFor(x => x.Currency).NotEmpty().Length(3).Equal("TRY");
        RuleFor(x => x.InitialStockOnHand).GreaterThanOrEqualTo(0).When(x => x.InitialStockOnHand.HasValue);
    }
}

public sealed class AdjustStockRequestValidator : AbstractValidator<AdjustStockRequest>
{
    public AdjustStockRequestValidator()
    {
        RuleFor(x => x.ProductId).NotEmpty();
        RuleFor(x => x.QuantityDelta).NotEqual(0);
        RuleFor(x => x.Note)
            .NotEmpty().WithMessage("Stok düzeltme nedeni zorunludur.")
            .MaximumLength(300);
    }
}

public sealed class CollectionTranslationInputValidator : AbstractValidator<CollectionTranslationInputDto>
{
    public CollectionTranslationInputValidator()
    {
        RuleFor(x => x.Locale).NotEmpty().Must(l => l is "tr" or "en")
            .WithMessage("Dil kodu 'tr' veya 'en' olmalıdır.");
        RuleFor(x => x.Name).NotEmpty().MaximumLength(250);
    }
}

public sealed class UpsertCollectionRequestValidator : AbstractValidator<UpsertCollectionRequest>
{
    public UpsertCollectionRequestValidator()
    {
        RuleFor(x => x.Slug).NotEmpty().MaximumLength(300)
            .Matches("^[a-z0-9]+(?:-[a-z0-9]+)*$")
            .WithMessage("Slug yalnızca küçük harf, rakam ve tire içerebilir.");
        RuleFor(x => x.Translations).NotEmpty()
            .Must(t => t.Any(x => x.Locale == "tr"))
            .WithMessage("Türkçe ('tr') çevirisi zorunludur.");
        RuleForEach(x => x.Translations).SetValidator(new CollectionTranslationInputValidator());
    }
}

public sealed class ReorderProductImagesRequestValidator : AbstractValidator<ReorderProductImagesRequest>
{
    public ReorderProductImagesRequestValidator()
    {
        RuleFor(x => x.ImageIds).NotEmpty();
    }
}
