using System;
using System.IO;
using Microsoft.Extensions.DependencyInjection;
using Adoracion.Core.Interfaces;
using Adoracion.Core.Settings;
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
            return services;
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