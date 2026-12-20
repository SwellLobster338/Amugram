using System;
using Amugram.Common;

namespace Amugram
{
    public static class Program
    {
        // Keep the generated UWP Application.Start entry pattern; log before creating App.
        static void Main(string[] args)
        {
            StartupDiagnostics.Begin();
            StartupDiagnostics.Stage("Process.entry");
            try
            {
                Windows.UI.Xaml.Application.Start(p =>
                {
                    StartupDiagnostics.Stage("Application.Start.callback");
                    try
                    {
                        new App();
                        StartupDiagnostics.Stage("Application.App.created");
                    }
                    catch (Exception ex)
                    {
                        StartupDiagnostics.Failure(ex, "Application.Start.callback");
                        throw;
                    }
                });
            }
            catch (Exception ex)
            {
                StartupDiagnostics.Failure(ex, "Process.Main");
                throw;
            }
        }
    }
}
