using System.Globalization;
using LMS.Data;
using LMS.Models.Entities;
using Microsoft.EntityFrameworkCore;

namespace LMS.Services
{
    public interface ISiteSettingsProvider
    {
        Task<SiteSettings> GetAsync();
        Task<LocalizationSettings> GetLocalizationAsync();
        Task<string> GetSiteNameAsync();
    }

    /// <summary>
    /// Loads the single SiteSettings row once per request so every layout and
    /// partial sees the same platform name/logo. Falls back to defaults while
    /// the database is being migrated or is temporarily unavailable.
    /// </summary>
    public sealed class SiteSettingsProvider : ISiteSettingsProvider
    {
        private readonly ApplicationDbContext _db;
        private readonly ILogger<SiteSettingsProvider> _logger;
        private SiteSettings? _settings;
        private LocalizationSettings? _localization;

        public SiteSettingsProvider(ApplicationDbContext db, ILogger<SiteSettingsProvider> logger)
        {
            _db = db;
            _logger = logger;
        }

        public async Task<SiteSettings> GetAsync()
        {
            if (_settings != null) return _settings;

            try
            {
                _settings = await _db.SiteSettings.AsNoTracking().FirstOrDefaultAsync();
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Could not load site settings; using defaults for this request.");
            }

            return _settings ??= new SiteSettings();
        }

        public async Task<LocalizationSettings> GetLocalizationAsync()
        {
            if (_localization != null) return _localization;

            try
            {
                _localization = await _db.LocalizationSettings.AsNoTracking().FirstOrDefaultAsync();
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Could not load localization settings; using defaults for this request.");
            }

            return _localization ??= new LocalizationSettings();
        }

        /// <summary>Returns the platform name in the active UI language.</summary>
        public async Task<string> GetSiteNameAsync()
        {
            var settings = await GetAsync();
            var useEnglish = !string.Equals(CultureInfo.CurrentUICulture.Name, "ar", StringComparison.OrdinalIgnoreCase)
                && !string.IsNullOrWhiteSpace(settings.SiteNameEn);
            return useEnglish ? settings.SiteNameEn ?? settings.SiteNameAr : settings.SiteNameAr;
        }
    }
}
