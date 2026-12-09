using Android.Util;
using Microsoft.Extensions.Logging;

namespace Extractor.App.Logging;

/// <summary>
/// ILogger → Android logcat, in Debug and Release builds. One tag for the whole app, so
/// <c>adb logcat -s Extractor</c> shows exactly our logs; the category goes in the message.
/// </summary>
public sealed class LogcatLoggerProvider : ILoggerProvider
{
    public const string Tag = "Extractor";

    public ILogger CreateLogger(string categoryName) => new LogcatLogger(categoryName[(categoryName.LastIndexOf('.') + 1)..]);

    public void Dispose() { }

    private sealed class LogcatLogger(string category) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => logLevel != LogLevel.None;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            if (!IsEnabled(logLevel)) return;

            var message = $"[{category}] {formatter(state, exception)}";
            if (eventId.Id != 0) message = $"{message} (event {eventId.Id})";
            if (exception is not null) message = $"{message}\n{exception}";

            Android.Util.Log.WriteLine(logLevel switch
            {
                LogLevel.Trace => LogPriority.Verbose,
                LogLevel.Debug => LogPriority.Debug,
                LogLevel.Information => LogPriority.Info,
                LogLevel.Warning => LogPriority.Warn,
                LogLevel.Error => LogPriority.Error,
                _ => LogPriority.Assert,
            }, Tag, message);
        }
    }
}
