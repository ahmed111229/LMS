using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Localization;
using LMS.Services;

namespace LMS.Helpers
{
    /// <summary>
    /// Uses the admin-configured default language from LocalizationSettings
    /// when neither the cookie nor the query string selected a culture.
    /// </summary>
    public sealed class SiteDefaultCultureProvider : RequestCultureProvider
    {
        private static readonly string[] Supported = { "ar", "en", "fr" };

        public override async Task<ProviderCultureResult?> DetermineProviderCultureResult(HttpContext httpContext)
        {
            var settings = httpContext.RequestServices.GetRequiredService<ISiteSettingsProvider>();
            var localization = await settings.GetLocalizationAsync();
            var culture = Supported.Contains(localization.DefaultLanguage)
                ? localization.DefaultLanguage
                : "ar";

            return new ProviderCultureResult(culture, culture);
        }
    }
}
