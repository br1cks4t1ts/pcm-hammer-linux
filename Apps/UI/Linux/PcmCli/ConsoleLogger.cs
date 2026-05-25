using PcmHacking;

namespace PcmCli
{
    /// <summary>
    /// Implements ILogger by writing user messages to stdout and debug messages to stderr.
    /// </summary>
    public class ConsoleLogger : ILogger
    {
        private readonly bool verbose;

        /// <summary>
        /// Constructor.
        /// </summary>
        public ConsoleLogger(bool verbose = false)
        {
            this.verbose = verbose;
        }

        /// <summary>
        /// Write a user-facing message to stdout.
        /// </summary>
        public void AddUserMessage(string message) =>
            Console.WriteLine($"[INFO] {message}");

        /// <summary>
        /// Write a debug message to stderr (only when --verbose is set).
        /// </summary>
        public void AddDebugMessage(string message)
        {
            if (this.verbose)
                Console.Error.WriteLine($"[DEBUG] {message}");
        }

        public void StatusUpdateActivity(string activity) { }
        public void StatusUpdateTimeRemaining(string remaining) { }
        public void StatusUpdateRetryCount(string retries) { }
        public void StatusUpdateKbps(string kbps) { }
        public void StatusUpdateReset() => Console.WriteLine();

        public void StatusUpdatePercentDone(string percent)
        {
            if (!string.IsNullOrEmpty(percent))
                Console.Write($"\r[PROGRESS] {percent}%   ");
        }

        public void StatusUpdateProgressBar(double completed, bool visible)
        {
            if (visible)
                Console.Write($"\r[PROGRESS] {completed:0.0}%   ");
        }
    }
}
