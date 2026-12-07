using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Localization;
using Microsoft.AspNetCore.Mvc;

namespace LMS.Controllers
{
    [AllowAnonymous]
    public sealed class LanguageController : Controller
    {
        private static readonly string[] Supported = { "ar", "en", "fr" };

        [HttpGet]
        public IActionResult Set(string? culture, string? returnUrl)
        {
            var selected = Supported.Contains(culture ?? string.Empty) ? culture! : "ar";

            Response.Cookies.Append(
                CookieRequestCultureProvider.DefaultCookieName,
                CookieRequestCultureProvider.MakeCookieValue(new RequestCulture(selected)),
                new CookieOptions
                {
                    Expires = DateTimeOffset.UtcNow.AddYears(1),
                    HttpOnly = true,
                    IsEssential = true,
                    SameSite = SameSiteMode.Lax,
                    Secure = Request.IsHttps
                });

            var target = Url.IsLocalUrl(returnUrl ?? string.Empty) ? returnUrl! : "/";
            return LocalRedirect(target);
        }
    }
}
