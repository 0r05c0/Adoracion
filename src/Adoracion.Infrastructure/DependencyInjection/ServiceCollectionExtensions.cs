using System;
using System.IO;
using Microsoft.Extensions.DependencyInjection;
using Adoracion.Core.Interfaces;
using Adoracion.Core.Favorites;
using Adoracion.Core.Library;
using Adoracion.Core.Playlists;
using Adoracion.Core.Settings;
using Adoracion.Infrastructure.Favorites;
using Adoracion.Infrastructure.Playlists;
using Adoracion.Infrastructure.Localization;
using Adoracion.Core.Media;
using Adoracion.Infrastructure.Engines;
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
            var loggingSwitch = new LoggingSwitch(UserSettingsFile.ForAppData().ReadLogging());
            return services.AddAdoracionInfrastructure(
                new LoggingService(Path.Combine(AppDataLocation.GetDirectory(), "logs"), loggingSwitch),
                loggingSwitch);
        }

        /// <summary>
        /// Registers all infrastructure services with a logger that was created before the container.
        /// </summary>
        /// <param name="services">The service collection.</param>
        /// <param name="logger">The logger already used during startup.</param>
        /// <param name="loggingSwitch">The switch that <paramref name="logger"/> reads.</param>
        public static IServiceCollection AddAdoracionInfrastructure(
            this IServiceCollection services,
            ILoggingService logger,
            LoggingSwitch loggingSwitch)
        {
            services.AddSingleton(logger);
            services.AddSingleton(loggingSwitch);
            services.AddSingleton(_ => UserSettingsFile.ForAppData());
            services.AddSingleton(provider => new LoggingSettingSync(
                provider.GetRequiredService<ISettingsStore>(),
                provider.GetRequiredService<LoggingSwitch>(),
                provider.GetRequiredService<UserSettingsFile>()));
            services.AddSingleton<IEngineAvailability>(_ => new InstalledEngineAvailability(AppContext.BaseDirectory));
            services.AddSingleton<IPlaybackService>(provider => new EnginePlayback(
                new Lazy<ISettingsStore>(() => provider.GetRequiredService<ISettingsStore>()),
                provider.GetRequiredService<IEngineAvailability>(),
                provider.GetRequiredService<ILoggingService>()));
            services.AddSingleton<IDurationProbe>(provider => (IDurationProbe)provider.GetRequiredService<IPlaybackService>());
            services.AddSingleton(provider => new DurationReader(provider.GetRequiredService<IDurationProbe>()));
            services.AddSingleton<ISettingsStore>(_ => CreateSettingsStore());
            services.AddSingleton<IFavoriteStore>(_ => CreateFavoriteStore());
            services.AddSingleton<IPlaylistStore>(_ => CreatePlaylistStore());
            services.AddSingleton(CreateLocalization);
            return services;
        }

        private static Adoracion.Core.Localization.Translations CreateLocalization(IServiceProvider services)
        {
            var settings = services.GetRequiredService<ISettingsStore>();
            var catalog = LanguageCatalogLoader.Load(Path.Combine(AppContext.BaseDirectory, "resources", "Languages.json"));
            return new Adoracion.Core.Localization.Translations(settings, catalog);
        }

        private static SqlitePlaylistStore CreatePlaylistStore()
        {
            return new SqlitePlaylistStore(
                AppDataLocation.GetDirectory(),
                Path.Combine(AppContext.BaseDirectory, "playlists.db"));
        }

        private static SqliteFavoriteStore CreateFavoriteStore()
        {
            return new SqliteFavoriteStore(
                AppDataLocation.GetDirectory(),
                MediaPathComparer.ForCurrentSystem(),
                Path.Combine(AppContext.BaseDirectory, "favorites.db"));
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