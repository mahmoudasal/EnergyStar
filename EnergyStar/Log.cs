using System.Diagnostics;

namespace EnergyStar
{
    internal static class Log
    {
        // Calls, including building the message, are removed when CONSOLE_LOG is not defined
        [Conditional("CONSOLE_LOG")]
        public static void Write(string message) => Console.WriteLine(message);
    }
}
