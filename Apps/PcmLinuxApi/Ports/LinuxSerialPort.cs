using System.IO.Ports;

namespace PcmHacking
{
    /// <summary>
    /// Serial port implementation for Linux. Wraps System.IO.Ports.SerialPort,
    /// adapting it to PcmHacking's IPort interface.
    /// </summary>
    public class LinuxSerialPort : IPort
    {
        private readonly string portName;
        private SerialPort? port;

        /// <summary>
        /// Constructor.
        /// </summary>
        public LinuxSerialPort(string portName)
        {
            this.portName = portName;
        }

        /// <summary>
        /// Returns the port device path (e.g. /dev/ttyUSB0).
        /// </summary>
        public override string ToString() => this.portName;

        /// <summary>
        /// Open the serial port.
        /// </summary>
        public Task OpenAsync(PortConfiguration configuration)
        {
            this.port?.Dispose();

            SerialPortConfiguration config = configuration as SerialPortConfiguration
                ?? throw new ArgumentException("Expected SerialPortConfiguration");

            this.port = new SerialPort(this.portName)
            {
                BaudRate = config.BaudRate,
                DataBits = 8,
                Parity = Parity.None,
                StopBits = StopBits.One,
                ReadBufferSize = 12000,
                WriteBufferSize = 12000,
                ReadTimeout = config.Timeout == 0 ? 1000 : config.Timeout,
            };

            if (this.port.IsOpen) this.port.Close();
            this.port.Open();
            this.port.BaseStream.ReadTimeout = this.port.ReadTimeout;

            if (config.DataReceived != null)
            {
                Task.Run(() => this.ReceiveLoop(config.DataReceived));
            }

            return Task.CompletedTask;
        }

        private async void ReceiveLoop(Action<byte[], int> callback)
        {
            byte[] buffer = new byte[100];
            while (this.port != null)
            {
                try
                {
                    int n = await this.port.BaseStream.ReadAsync(buffer, 0, buffer.Length);
                    if (n > 0) callback(buffer, n);
                }
                catch (ObjectDisposedException) { break; }
                catch { }
            }
        }

        /// <summary>
        /// Change the baud rate of the open port.
        /// </summary>
        public Task ChangeBaudRate(int baudRate)
        {
            this.port!.BaudRate = baudRate;
            this.port.DiscardInBuffer();
            return Task.CompletedTask;
        }

        /// <summary>
        /// Close and release the serial port.
        /// </summary>
        public void Dispose()
        {
            this.port?.Dispose();
            this.port = null;
        }

        /// <summary>
        /// Send a sequence of bytes over the serial port.
        /// </summary>
        public async Task Send(byte[] buffer)
        {
            await this.port!.BaseStream.WriteAsync(buffer, 0, buffer.Length);
            await this.port.BaseStream.FlushAsync();
        }

        /// <summary>
        /// Receive a sequence of bytes from the serial port.
        /// </summary>
        public Task<int> Receive(byte[] buffer, int offset, int count)
        {
            try
            {
                return TimeoutUtilities.TaskWithTimeoutAndException(
                    Task.Run(() => this.port!.Read(buffer, offset, count)),
                    TimeSpan.FromMilliseconds(this.port!.ReadTimeout));
            }
            catch (TimeoutException)
            {
                return Task.FromResult(0);
            }
        }

        /// <summary>
        /// Discard anything in the input and output buffers.
        /// </summary>
        public Task DiscardBuffers()
        {
            this.port!.DiscardInBuffer();
            this.port.DiscardOutBuffer();
            return Task.FromResult(0);
        }

        /// <summary>
        /// Set the read timeout.
        /// </summary>
        public void SetTimeout(int milliseconds) =>
            this.port!.ReadTimeout = milliseconds;

        /// <summary>
        /// Returns the number of bytes waiting in the receive queue.
        /// </summary>
        public Task<int> GetReceiveQueueSize() =>
            Task.FromResult(this.port!.BytesToRead);
    }
}
