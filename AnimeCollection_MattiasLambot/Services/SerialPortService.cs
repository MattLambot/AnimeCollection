using System;
using System.IO.Ports;
using System.Text;

namespace AnimeCollection.Services;

// Driver serie pour le scanner M900D
public class SerialPortService : IDisposable
{
    private SerialPort? _port;
    private readonly StringBuilder _buffer = new();
    private readonly object _bufferLock = new();

    public event EventHandler<string>? BarcodeScanned;
    public event EventHandler<string>? ConnectionLost;

    public bool IsConnected => _port is { IsOpen: true };
    public string? CurrentPort => _port?.PortName;

    public static string[] GetAvailablePorts() => SerialPort.GetPortNames();

    public void Connect(string portName)
    {
        Disconnect();

        var port = new SerialPort(portName)
        {
            BaudRate = 9600,
            DataBits = 8,
            Parity = Parity.None,
            StopBits = StopBits.One,
            Handshake = Handshake.None,
            ReadTimeout = 500,
            WriteTimeout = 500,
            NewLine = "\r\n"
        };

        port.DataReceived += OnDataReceived;
        port.ErrorReceived += OnErrorReceived;
        port.Open();
        _port = port;
    }

    public void Disconnect()
    {
        var port = _port;
        _port = null;
        if (port is null) return;

        try
        {
            port.DataReceived -= OnDataReceived;
            port.ErrorReceived -= OnErrorReceived;
            if (port.IsOpen) port.Close();
        }
        catch { }
        finally
        {
            port.Dispose();
            lock (_bufferLock) _buffer.Clear();
        }
    }

    // reception et assemblage donnees serie
    private void OnDataReceived(object sender, SerialDataReceivedEventArgs e)
    {
        var port = _port;
        if (port is null || !port.IsOpen) return;

        try
        {
            var chunk = port.ReadExisting();
            if (string.IsNullOrEmpty(chunk)) return;

            string? completed = null;
            lock (_bufferLock)
            {
                _buffer.Append(chunk);
                var content = _buffer.ToString();
                var newlineIndex = content.IndexOfAny(new[] { '\r', '\n' });
                if (newlineIndex >= 0)
                {
                    completed = content.Substring(0, newlineIndex).Trim();
                    var rest = content.Substring(newlineIndex).TrimStart('\r', '\n');
                    _buffer.Clear();
                    _buffer.Append(rest);
                }
            }

            if (!string.IsNullOrEmpty(completed))
                BarcodeScanned?.Invoke(this, completed);
        }
        catch (TimeoutException) { }
        catch (Exception ex)
        {
            ConnectionLost?.Invoke(this, ex.Message);
        }
    }

    private void OnErrorReceived(object sender, SerialErrorReceivedEventArgs e)
    {
        ConnectionLost?.Invoke(this, e.EventType.ToString());
    }

    public void Dispose()
    {
        Disconnect();
        GC.SuppressFinalize(this);
    }
}
