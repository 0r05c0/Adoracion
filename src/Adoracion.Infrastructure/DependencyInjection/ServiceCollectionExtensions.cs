using Microsoft.Extensions.DependencyInjection;
using Adoracion.Core.Interfaces;
using Adoracion.Infrastructure.Services;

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
            return services;
        }
    }
}