using NVMeDriverPatcher.Interop;

namespace NVMeDriverPatcher.Services;

/// <summary>Walks the PnP device tree through cfgmgr32.</summary>
internal static class PnpDeviceTreeService
{
    /// <summary>
    /// The instance ID of a device's parent (a disk's storage controller), or null when the
    /// device isn't present or the tree can't be read.
    /// </summary>
    internal static unsafe string? GetParentDeviceId(string deviceId)
    {
        if (string.IsNullOrWhiteSpace(deviceId)) return null;
        var locate = NativeMethods.CM_Locate_DevNode(
            out var devInst, deviceId, NativeMethods.CM_LOCATE_DEVNODE_NORMAL);
        if (locate != NativeMethods.CR_SUCCESS) return null;
        var parentResult = NativeMethods.CM_Get_Parent(out var parentDevInst, devInst, 0);
        if (parentResult != NativeMethods.CR_SUCCESS) return null;
        var sizeResult = NativeMethods.CM_Get_Device_ID_Size(out var length, parentDevInst, 0);
        if (sizeResult != NativeMethods.CR_SUCCESS || length == 0 || length > 4096) return null;

        var buffer = new char[length + 1];
        fixed (char* pointer = buffer)
        {
            var idResult = NativeMethods.CM_Get_Device_ID(parentDevInst, pointer, (uint)buffer.Length, 0);
            return idResult == NativeMethods.CR_SUCCESS ? new string(buffer, 0, (int)length) : null;
        }
    }
}
