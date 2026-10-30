using System;
using System.IO;
using Microsoft.Extensions.DependencyInjection;
using Adoracion.Core.Interfaces;
using Adoracion.Core.Settings;
using Adoracion.Infrastructure.Localization;
using Adoracion.Infrastructure.Services;
using Adoracion.Infrastructure.Settings;

namespace Adoracion.Infrastructure.DependencyInjection
{
    public static class ServiceCollectionExtensions
    {
        /// <summary>
        /// Registers all infrastructure services.
        /// </summary>
        public static IServiceCollection AddAdoracionInfrastructure(this IServiceCollection services)
        {
            services.AddSingleton<ILoggingService, LoggingService>();
            services.AddSingleton<IPlaybackService, PlaybackService>();
            services.AddSingleton<ISettingsStore>(_ => CreateSettingsStore());
            services.AddSingleton(CreateLocalization);
            return services;
        }

        private static Adoracion.Core.Localization.Translations CreateLocalization(IServiceProvider services)
        {
            var settings = services.GetRequiredService<ISettingsStore>();
            var catalog = LanguageCatalogLoader.Load(Path.Combine(AppContext.BaseDirectory, "resources", "Languages.json"));
            return new Adoracion.Core.Localization.Translations(settings, catalog);
        }

        private static SqliteSettingsStore CreateSettingsStore()
        {
            var installDirectory = AppContext.BaseDirectory;
            return new SqliteSettingsStore(
                AppDataLocation.GetDirectory(),
                Path.Combine(installDirectory, "settings.db"),
                Path.Combine(installDirectory, "UserSettings.json"));
        }
    }
}