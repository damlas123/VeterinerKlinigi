using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.ModelBinding.Metadata;
using VeterinerKlinigi.Business.Common;

namespace VeterinerKlinigi.Web.Infrastructure;

/// <summary>
/// ASP.NET Core, int / bool / DateOnly gibi boş bırakılamayan alanlar için kendiliğinden bir "zorunlu" kuralı
/// üretir. Bu otomatik kuralın mesajı İngilizcedir ("The Veteriner field is required.") ve formlarda
/// (data-val-required) bu haliyle görünüyordu. Böyle alanlara, [Required] yazılmamışsa, Türkçe mesajlı
/// bir [Required] eklenir; elle yazılmış kurallara dokunulmaz.
/// </summary>
public sealed class TurkishRequiredMetadataProvider : IValidationMetadataProvider
{
    public void CreateValidationMetadata(ValidationMetadataProviderContext context)
    {
        if (context.Key.MetadataKind != ModelMetadataKind.Property)
        {
            return;
        }

        var type = context.Key.ModelType;
        var isNonNullableValueType = type.IsValueType && Nullable.GetUnderlyingType(type) is null;
        if (!isNonNullableValueType)
        {
            return;
        }

        var validators = context.ValidationMetadata.ValidatorMetadata;
        if (!validators.OfType<RequiredAttribute>().Any())
        {
            validators.Add(new RequiredAttribute { ErrorMessage = ValidationMessages.Required });
        }
    }
}
