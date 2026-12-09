using Android.Runtime;
using Microsoft.Extensions.Logging;

namespace Extractor.App.Logging;

/// <summary>
/// Last line of defence: anything that escapes every other handler is logged as Critical before the process dies.
/// Production: forward these to a crash reporter (e.g. Sentry) here; it was cut for the time box (README "What I left out").
/// </summary>
public static partial class GlobalExceptionHandlers
{
    public static void Register(ILogger logger)
    {
        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
            LogUnhandled(logger, e.ExceptionObject as Exception, "AppDomain", e.IsTerminating);

        TaskScheduler.UnobservedTaskException += (_, e) =>
        {
            LogUnhandled(logger, e.Exception, "TaskScheduler", false);
            e.SetObserved();   // a forgotten task must not take the app down
        };

        AndroidEnvironment.UnhandledExceptionRaiser += (_, e) =>
            LogUnhandled(logger, e.Exception, "Android", true);
    }

    [LoggerMessage(EventId = 9001, Level = LogLevel.Critical, Message = "Unhandled exception from {Source} (terminating: {IsTerminating})")]
    private static partial void LogUnhandled(ILogger logger, Exception? exception, string source, bool isTerminating);
}
