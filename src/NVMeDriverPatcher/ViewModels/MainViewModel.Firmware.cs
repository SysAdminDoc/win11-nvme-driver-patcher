using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NVMeDriverPatcher.Models;
using NVMeDriverPatcher.Services;

namespace NVMeDriverPatcher.ViewModels;

// The firmware-update roundtrip, the GUI side of the CLI's disable-for-update and
// re-enable-after-update. Vendor SSD tools often can't see a drive on nvmedisk.sys, so the
// patch comes off for the update and goes back on with the profile and options it had.
// Both commands run the normal Remove/Apply flows, so every gate, prompt and checkpoint
// those have still applies.
public partial class MainViewModel
{
    internal const string FirmwareUpdateIdleText =
        "Vendor SSD tools often can't see a drive on nvmedisk.sys. Turn native NVMe off, update the firmware, " +
        "then turn it back on with the same profile and options.";

    [ObservableProperty] private bool _firmwareUpdatePending;
    [ObservableProperty] private string _firmwareUpdateText = FirmwareUpdateIdleText;
    [ObservableProperty] private string _firmwareUpdateGuideText = string.Empty;

    private bool _lastApplySucceeded;
    private bool _lastRemoveSucceeded;
    private bool _firmwareCommandRunning;

    /// <summary>Shown while the patch is installed, while a firmware update is pending, or mid-roundtrip.</summary>
    public bool ShowFirmwareUpdatePanel => RemoveEnabled || FirmwareUpdatePending || _firmwareCommandRunning;
    public bool ShowFirmwareDisableButton => !FirmwareUpdatePending;
    public bool HasFirmwareUpdateGuide => FirmwareUpdatePending && !string.IsNullOrWhiteSpace(FirmwareUpdateGuideText);

    partial void OnRemoveEnabledChanged(bool value) => OnPropertyChanged(nameof(ShowFirmwareUpdatePanel));

    partial void OnFirmwareUpdatePendingChanged(bool value)
    {
        OnPropertyChanged(nameof(ShowFirmwareUpdatePanel));
        OnPropertyChanged(nameof(ShowFirmwareDisableButton));
        OnPropertyChanged(nameof(HasFirmwareUpdateGuide));
    }

    partial void OnFirmwareUpdateGuideTextChanged(string value) => OnPropertyChanged(nameof(HasFirmwareUpdateGuide));

    // UI-thread only and no I/O: the marker comes from the background patch-state gather.
    private void ApplyFirmwareUpdateState(FirmwareUpdatePendingState? marker)
    {
        FirmwareUpdatePending = marker is not null;
        FirmwareUpdateText = marker is null
            ? FirmwareUpdateIdleText
            : FirmwareUpdateWorkflowService.DescribePending(marker);
        FirmwareUpdateGuideText = marker is null || _preflight is null
            ? string.Empty
            : FirmwareUpdateWorkflowService.BuildDisableInstructions(FirmwareUpdateWorkflowService.BuildNudges(_preflight));
    }

    [RelayCommand]
    private async Task DisableForFirmwareUpdate()
    {
        if (_firmwareCommandRunning) return;
        _firmwareCommandRunning = true;
        OnPropertyChanged(nameof(ShowFirmwareUpdatePanel));
        try
        {
            // Read what's installed before removing it, so re-enable puts back exactly this even
            // if the settings change in between.
            var installed = await Task.Run(() => FirmwareUpdateWorkflowService.InstalledSelection(
                RegistryService.GetPatchStatus().Keys, RegistryService.IsServerKeyApplied(), Config));
            var disabledAt = DateTime.UtcNow.ToString("o");
            Log($"Turning native NVMe off for a firmware update ({installed.Profile} profile remembered).");

            await RemovePatch();
            if (!_lastRemoveSucceeded)
            {
                Log("Native NVMe is still on, so nothing was remembered for the firmware update. Try again once Remove succeeds.", "WARNING");
                return;
            }

            await Task.Run(() => FirmwareUpdateWorkflowService.WriteMarker(
                Config, installed.Profile, disabledAt, installed.IncludeServerKey, installed.IncludeStandaloneFuture));
            if (_preflight is not null)
                Log(FirmwareUpdateWorkflowService.BuildDisableInstructions(FirmwareUpdateWorkflowService.BuildNudges(_preflight)));
            try { EventLogService.Write("Native NVMe disabled for firmware update"); } catch { }
            ToastService.Show("Ready for the firmware update",
                "Restart, update the drive, then use Re-enable.", ToastType.Info, Config.EnableToasts);
        }
        catch (Exception ex)
        {
            RecoverOperationFailure("Turn off for firmware update", ex);
        }
        finally
        {
            _firmwareCommandRunning = false;
            await RefreshPatchStateAsync();
            OnPropertyChanged(nameof(ShowFirmwareUpdatePanel));
        }
    }

    [RelayCommand]
    private async Task ReEnableAfterFirmwareUpdate()
    {
        if (_firmwareCommandRunning) return;
        _firmwareCommandRunning = true;
        OnPropertyChanged(nameof(ShowFirmwareUpdatePanel));
        try
        {
            var workingDir = Config.WorkingDir;
            var marker = await Task.Run(() => FirmwareUpdateWorkflowService.ReadMarker(workingDir));
            var (profile, hadMarker) = FirmwareUpdateWorkflowService.ResolveReEnableProfile(marker, Config);
            if (!hadMarker)
                Log("No firmware-update marker found. Re-enabling with the current profile.", "WARNING");

            // Group Policy pins win over what was remembered, the same as the CLI.
            if (PatchProfileEditable)
            {
                IsSafeModeSelected = profile == PatchProfile.Safe;
                IsFullModeSelected = profile == PatchProfile.Full;
            }
            else if (profile != Config.PatchProfile)
            {
                Log($"Group Policy pins the profile to {Config.PatchProfile}, so the {profile} profile from before the firmware update was ignored.", "WARNING");
            }
            if (marker?.IncludeServerKey is bool server && ServerKeyEditable)
                IncludeServerKey = server;
            if (marker?.IncludeStandaloneFuture is bool future && StandaloneFutureEditable)
                IncludeStandaloneFuture = future;
            Log($"Re-enabling native NVMe after the firmware update ({Config.PatchProfile} profile).");

            await ApplyPatch();
            if (!_lastApplySucceeded)
            {
                Log("Re-enable didn't finish, so the firmware-update marker stays. Fix what Apply reported and try again.", "WARNING");
                return;
            }

            await Task.Run(() => FirmwareUpdateWorkflowService.ClearMarker(Config));
            try { EventLogService.Write("Native NVMe re-enabled after firmware update"); } catch { }
        }
        catch (Exception ex)
        {
            RecoverOperationFailure("Re-enable after firmware update", ex);
        }
        finally
        {
            _firmwareCommandRunning = false;
            await RefreshPatchStateAsync();
            OnPropertyChanged(nameof(ShowFirmwareUpdatePanel));
        }
    }
}
