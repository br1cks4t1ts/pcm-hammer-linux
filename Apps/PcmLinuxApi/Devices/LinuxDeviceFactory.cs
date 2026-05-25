namespace PcmHacking
{
    /// <summary>
    /// Creates devices for use on Linux. Analogous to DeviceFactory in PcmLibraryWindowsApi,
    /// but without J2534 or Bluetooth support.
    /// </summary>
    public class LinuxDeviceFactory
    {
        /// <summary>
        /// Auto-detect a serial device on the given port path (e.g. /dev/ttyUSB0).
        /// Returns an initialized Device or null if detection fails.
        /// </summary>
        public static Device CreateSerialDevice(string portPath, ILogger logger)
        {
            IPort port = new LinuxSerialPort(portPath);
            return new ElmDevice(port, logger);
        }

        /// <summary>
        /// Returns a mock device backed by a simulated PCM, for testing without hardware.
        /// </summary>
        public static Device CreateMockDevice(ILogger logger)
        {
            IPort port = new MockPort(logger);
            return new MockDevice(port, logger);
        }
    }
}
