using Microsoft.AspNetCore.Mvc.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;
using Microsoft.Extensions.Localization;
using System.ComponentModel.DataAnnotations;
using VeterinerKlinigi.Business.Validation;

namespace VeterinerKlinigi.Web.Infrastructure;

/// <summary>
/// [NotInPast] ve [NotInFuture] özniteliklerinin istemci tarafı karşılığı.
/// Forma data-val-notinpast / data-val-notinfuture öznitelikleri yazılır; wwwroot/js/validation-tr.js
/// bu kuralları jQuery Validation'a ekler. Diğer öznitelikler ASP.NET Core'un varsayılan sağlayıcısına bırakılır.
/// </summary>
public sealed class DateValidationAdapterProvider : IValidationAttributeAdapterProvider
{
    private readonly ValidationAttributeAdapterProvider _default = new();

    public IAttributeAdapter? GetAttributeAdapter(ValidationAttribute attribute, IStringLocalizer? stringLocalizer)
        => attribute switch
        {
            NotInPastAttribute notInPast => new TodayComparisonAdapter(notInPast, "notinpast", stringLocalizer),
            NotInFutureAttribute notInFuture => new TodayComparisonAdapter(notInFuture, "notinfuture", stringLocalizer),
            _ => _default.GetAttributeAdapter(attribute, stringLocalizer)
        };

    private sealed class TodayComparisonAdapter(TodayComparisonAttribute attribute, string rule, IStringLocalizer? stringLocalizer)
        : AttributeAdapterBase<TodayComparisonAttribute>(attribute, stringLocalizer)
    {
        public override void AddValidation(ClientModelValidationContext context)
        {
            MergeAttribute(context.Attributes, "data-val", "true");
            MergeAttribute(context.Attributes, "data-val-" + rule, GetErrorMessage(context));
        }

        public override string GetErrorMessage(ModelValidationContextBase validationContext)
            => GetErrorMessage(validationContext.ModelMetadata, validationContext.ModelMetadata.GetDisplayName());
    }
}
