using Microsoft.Maui.Controls;
using Microsoft.Extensions.DependencyInjection;
using System;

namespace PunchKioskMobile.Services
{
    public static class ServiceHelper
    {
        public static T GetService<T>() where T : class =>
            Current.GetService<T>() ?? throw new InvalidOperationException($"Service {typeof(T)} not found.");

        private static IServiceProvider Current =>
            Application.Current?.Handler?.MauiContext?.Services
            ?? throw new InvalidOperationException("MauiContext not available.");
    }
}
