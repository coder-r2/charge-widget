using System.ComponentModel;
using System.IO;
using Microsoft.Win32.SafeHandles;
using Windows.Win32;
using Windows.Win32.Storage.FileSystem;

namespace ChargeWidget.Platform.Hid;

/// <summary>
/// An open, overlapped, <b>shared</b> read/write handle to one HID collection.
/// Never opened exclusively, so other software (e.g. NGENUITY) keeps working (SPEC §5.2).
/// </summary>
internal sealed class HidConnection : IDisposable
{
    private const uint GenericRead = 0x80000000;
    private const uint GenericWrite = 0x40000000;

    private readonly SafeFileHandle _handle;
    private readonly FileStream _stream;

    public HidDeviceInfo Info { get; }

    private HidConnection(HidDeviceInfo info, SafeFileHandle handle)
    {
        Info = info;
        _handle = handle;
        _stream = new FileStream(handle, FileAccess.ReadWrite, bufferSize: 0, isAsync: true);
    }

    public static HidConnection Open(HidDeviceInfo info)
    {
        var handle = PInvoke.CreateFile(info.Path, GenericRead | GenericWrite,
            FILE_SHARE_MODE.FILE_SHARE_READ | FILE_SHARE_MODE.FILE_SHARE_WRITE,
            null, FILE_CREATION_DISPOSITION.OPEN_EXISTING,
            FILE_FLAGS_AND_ATTRIBUTES.FILE_FLAG_OVERLAPPED, null);
        if (handle.IsInvalid) throw new Win32Exception();
        return new HidConnection(info, handle);
    }

    /// <summary>
    /// Writes one output report. <paramref name="report"/> starts with the report ID and is
    /// zero-padded to the collection's output report length.
    /// </summary>
    public async Task WriteOutputReportAsync(ReadOnlyMemory<byte> report, CancellationToken ct = default)
    {
        if (Info.OutputReportLength == 0) throw new InvalidOperationException($"{Info.Label} has no output reports.");
        if (report.Length > Info.OutputReportLength)
            throw new ArgumentException($"Report is {report.Length} bytes; collection allows {Info.OutputReportLength}.");

        var buffer = new byte[Info.OutputReportLength];
        report.CopyTo(buffer);
        await _stream.WriteAsync(buffer, ct).ConfigureAwait(false);
    }

    /// <summary>Reads the next input report (interrupt IN). Returns null on timeout.</summary>
    public async Task<byte[]?> ReadInputReportAsync(TimeSpan timeout, CancellationToken ct = default)
    {
        if (Info.InputReportLength == 0) throw new InvalidOperationException($"{Info.Label} has no input reports.");

        using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        cts.CancelAfter(timeout);
        var buffer = new byte[Info.InputReportLength];
        try
        {
            int n = await _stream.ReadAsync(buffer, cts.Token).ConfigureAwait(false);
            return n == buffer.Length ? buffer : buffer[..n];
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            return null;
        }
    }

    /// <summary>Synchronous GET_REPORT(Input) for <paramref name="reportId"/>. Returns null if the device refuses.</summary>
    public byte[]? GetInputReport(byte reportId)
    {
        var buffer = new byte[Info.InputReportLength];
        buffer[0] = reportId;
        return PInvoke.HidD_GetInputReport(_handle, buffer) ? buffer : null;
    }

    public void Dispose()
    {
        _stream.Dispose();
        _handle.Dispose();
    }
}
