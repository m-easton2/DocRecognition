using StratusDocRecognition.Shared.Config;

namespace StratusDocRecognition.Server.Code.HostedServices
{
    public class ExampleBackgroundService : BackgroundService
    {
        private IServiceProvider ServiceProvider;

        private AppSettings Settings;

        private static NLog.Logger _logger = NLog.LogManager.GetCurrentClassLogger();

        public ExampleBackgroundService(IServiceProvider ServProvider)
        {
            this.ServiceProvider = ServProvider;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            _logger.Log(NLog.LogLevel.Debug, $"{nameof(ExampleBackgroundService)} is starting. Work will start in 60 seconds.");

            try
            {
                await Task.Delay(60 * 1000, stoppingToken);
            }
            catch (TaskCanceledException exception)
            {
                _logger.Log(NLog.LogLevel.Debug, "TaskCanceledException Error", exception);
                return;
            }

            stoppingToken.Register(() => _logger.Log(NLog.LogLevel.Debug, $"{nameof(ExampleBackgroundService)} background task is stopping."));


            while (!stoppingToken.IsCancellationRequested)
            {
                _logger.Log(NLog.LogLevel.Debug, $"{nameof(ExampleBackgroundService)} starting work...");

                var StartTime = DateTime.UtcNow;

                try
                {
                    //do the work here
                }
                catch (Exception e)
                {
                    _logger.Error(e, $"{nameof(ExampleBackgroundService)} Execution Error");
                }

                try
                {
                    //pause 60 seconds
                    await Task.Delay(60 * 1000, stoppingToken);
                }
                catch (TaskCanceledException exception)
                {
                    _logger.Log(NLog.LogLevel.Debug, "TaskCanceledException Error", exception);
                }
            }

            _logger.Log(NLog.LogLevel.Debug, $"IndicatorWorker background task is stopping.");
        }
    }
}
