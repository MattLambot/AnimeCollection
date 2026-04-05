using System;
using System.IO.Ports;

namespace AnimeCollection.Services;

public class SerialPortService : IDisposable
{
    private SerialPort? _serialPort;

    public event EventHandler<string>? BarcodeScanned;
    public bool IsConnected => _serialPort?.IsOpen ?? false;

    public static string[] GetAvailablePorts() => SerialPort.GetPortNames();

    public void Connect(string portName)
    {
        Disconnect();
        _serialPort = new SerialPort(portName)
        {
            BaudRate = 9600, DataBits = 8, Parity = Parity.None,
            StopBits = StopBits.One, Handshake = Handshake.None,
            ReadTimeout = 500, WriteTimeout = 500
        };
        _serialPort.DataReceived += OnDataReceived;
        _serialPort.Open();
    }

    public void Disconnect()
    {
        if (_serialPort is { IsOpen: true })
        {
            _serialPort.DataReceived -= OnDataReceived;
            _serialPort.Close();
        }
        _serialPort?.Dispose();
        _serialPort = null;
    }

    private void OnDataReceived(object sender, SerialDataReceivedEventArgs e)
    {
        if (_serialPort == null) return;
        try
        {
            var data = _serialPort.ReadLine().Trim();
            if (!string.IsNullOrEmpty(data))
                BarcodeScanned?.Invoke(this, data);
        }
        catch (TimeoutException) { }
    }

    public void Dispose()
    {
        Disconnect();
        GC.SuppressFinalize(this);
    }
}
