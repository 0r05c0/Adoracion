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
            // 1. Creates exactly ONE instance of PlaybackService in memory.
            services.AddSingleton<PlaybackService>(); 
            // 2. Whenever a class asks for IPlaybackService, hand them that exact same instance.
            services.AddSingleton<IPlaybackService>(sp => sp.GetRequiredService<PlaybackService>());
            return services;
        }
    }
}