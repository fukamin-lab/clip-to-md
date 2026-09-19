using System.Runtime.InteropServices;
using System.Text;

namespace MdSave.Core;

/// <summary>
/// Gets the maximum length of one file-name component for the volume that
/// contains a save folder.  This intentionally does not apply MAX_PATH: that
/// is a separate constraint of the final full path and of the actual I/O API.
/// </summary>
public interface IFileNameLimitProvider
{
    int GetMaximumComponentLength(string directory);
}

public sealed class VolumeFileNameLimitProvider : IFileNameLimitProvider
{
    public const int FallbackMaximumComponentLength = 255;

    private readonly Func<string, int?>? _limitResolver;

    public VolumeFileNameLimitProvider() { }

    // Lets focused tests exercise fallback and boundary behavior without
    // depending on a particular mounted volume.
    internal VolumeFileNameLimitProvider(Func<string, int?> limitResolver)
    {
        _limitResolver = limitResolver;
    }

    public int GetMaximumComponentLength(string directory)
    {
        if (string.IsNullOrWhiteSpace(directory))
        {
            return FallbackMaximumComponentLength;
        }

        try
        {
            var limit = _limitResolver?.Invoke(directory) ?? ReadVolumeLimit(directory);
            return limit is > 0 and <= ushort.MaxValue
                ? limit.Value
                : FallbackMaximumComponentLength;
        }
        catch
        {
            return FallbackMaximumComponentLength;
        }
    }

    private static int? ReadVolumeLimit(string directory)
    {
        var mountPoint = new StringBuilder(32768);
        if (!GetVolumePathName(directory, mountPoint, mountPoint.Capacity))
        {
            return null;
        }

        var volumeName = new StringBuilder(261);
        var fileSystemName = new StringBuilder(261);
        if (!GetVolumeInformation(
                mountPoint.ToString(), volumeName, volumeName.Capacity,
                out _, out uint maximumComponentLength, out _,
                fileSystemName, fileSystemName.Capacity))
        {
            return null;
        }

        return maximumComponentLength <= int.MaxValue ? (int)maximumComponentLength : null;
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true, EntryPoint = "GetVolumePathNameW")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetVolumePathName(string fileName, StringBuilder volumePathName, int bufferLength);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true, EntryPoint = "GetVolumeInformationW")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetVolumeInformation(
        string rootPathName,
        StringBuilder volumeNameBuffer,
        int volumeNameSize,
        out uint volumeSerialNumber,
        out uint maximumComponentLength,
        out uint fileSystemFlags,
        StringBuilder fileSystemNameBuffer,
        int fileSystemNameSize);
}
