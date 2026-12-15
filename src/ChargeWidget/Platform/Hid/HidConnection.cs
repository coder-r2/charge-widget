using System.ComponentModel;
using System.IO;
using Microsoft.Win32.SafeHandles;
using Windows.Win32;
using Windows.Win32.Storage.FileSystem;

namespace ChargeWidget.Platform.Hid;

/// <summary>Report-level access to one HID collection. Lets providers be tested against a fake device.</summary>
internal interface IHidReportChannel : IDisposable
{
    /// <summary>Writes one output report; <paramref name="report"/> starts with the report ID.</summary>
    Task WriteAsync(ReadOnlyMemory<byte> report, CancellationToken ct);

    /// <summary>Waits for the next input report. Throws <see cref="IOException"/> once the device is gone.</summary>
    Task<byte[]> ReadAsync(CancellationToken ct);
}

/// <summary>
/// An open, overlapped, <b>shared</b> read/write handle to one HID collection.
/// Never opened exclusively, so other software (e.g. NGENUITY) keeps working (SPEC §5.2).
/// Unbuffered (<c>bufferSize: 0</c>), so a read may be pending while a request is written (verified on the dongle).
/// </summary>
internal sealed class HidConnection : IHidReportChannel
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
        // FileStream, not RandomAccess: RandomAccess's public API refuses unseekable handles such as HID.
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

    /// <summary>Reads the next input report (interrupt IN), waiting as long as it takes.</summary>
    public async Task<byte[]> ReadAsync(CancellationToken ct)
    {
        if (Info.InputReportLength == 0) throw new InvalidOperationException($"{Info.Label} has no input reports.");

        var buffer = new byte[Info.InputReportLength];
        int n = await _stream.ReadAsync(buffer, ct).ConfigureAwait(false);
        if (n == 0) throw new IOException($"{Info.Label} returned no data.");
        return n == buffer.Length ? buffer : buffer[..n];
    }

    /// <summary>Reads the next input report (interrupt IN). Returns null on timeout.</summary>
    public async Task<byte[]?> ReadInputReportAsync(TimeSpan timeout, CancellationToken ct = default)
    {
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        cts.CancelAfter(timeout);
        try
        {
            return await ReadAsync(cts.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            return null;
        }
    }

    Task IHidReportChannel.WriteAsync(ReadOnlyMemory<byte> report, CancellationToken ct) => WriteOutputReportAsync(report, ct);

    public void Dispose()
    {
        _stream.Dispose();
        _handle.Dispose();
    }
}
