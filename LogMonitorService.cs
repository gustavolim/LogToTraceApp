using Microsoft.Extensions.Hosting;
using OpenTelemetry.Trace;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Text;

namespace LogToTraceApp
{
    public class LogMonitorService : BackgroundService
    {
        private readonly LogMonitorConfig _config;
        private readonly ActivitySource _activitySource = new("LogTraceSource");
        private readonly ConcurrentDictionary<string, long> _fileOffsets = new();

        public LogMonitorService(LogMonitorConfig config)
        {
            _config = config;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                foreach (var app in _config.Applications)
                {
                    try
                    {
                        if (!File.Exists(app.LogFilePath)) continue;

                        var offset = _fileOffsets.GetOrAdd(app.LogFilePath, 0);

                        using var fs = new FileStream(app.LogFilePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
                        fs.Seek(offset, SeekOrigin.Begin);

                        using var reader = new StreamReader(fs, Encoding.UTF8);
                        while (!reader.EndOfStream)
                        {
                            var line = await reader.ReadLineAsync();
                            if (line == null) continue;

                            var code = ExtractLogCode(line);
                            if (code != null && _config.LogTypes.TryGetValue(code, out var level))
                            {
                                using var activity = _activitySource.StartActivity($"{app.ApplicationName}-{code}", ActivityKind.Internal);
                                activity?.SetTag("log.level", level);
                                activity?.SetTag("log.message", line);
                                activity?.SetTag("application", app.ApplicationName);
                                activity?.SetTag("log.code", code);
                            }
                        }

                        _fileOffsets[app.LogFilePath] = fs.Position;
                    }
                    catch (Exception ex)
                    {
                        Console.WriteLine($"Erro ao ler {app.LogFilePath}: {ex.Message}");
                    }
                }

                await Task.Delay(10000, stoppingToken);
            }
        }

        private string? ExtractLogCode(string line)
        {
            var parts = line.Split(' ');
            return parts.FirstOrDefault(p => p.Length == 4 && char.IsDigit(p[0]) && char.IsLetter(p[3]));
        }
    }
}