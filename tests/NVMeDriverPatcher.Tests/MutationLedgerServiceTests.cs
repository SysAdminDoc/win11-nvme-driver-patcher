using NVMeDriverPatcher.Models;
using NVMeDriverPatcher.Services;

namespace NVMeDriverPatcher.Tests;

public sealed class MutationLedgerServiceTests
{
    [Theory]
    [InlineData(MutationOperationPhase.Prepared, false, InterruptedMutationAction.RestoreOriginalState)]
    [InlineData(MutationOperationPhase.Prepared, true, InterruptedMutationAction.OperationStillRunning)]
    [InlineData(MutationOperationPhase.Applied, false, InterruptedMutationAction.RestoreOriginalState)]
    [InlineData(MutationOperationPhase.Applied, true, InterruptedMutationAction.OperationStillRunning)]
    [InlineData(MutationOperationPhase.RebootPending, false, InterruptedMutationAction.ResumePostRebootVerification)]
    [InlineData(MutationOperationPhase.Verified, false, InterruptedMutationAction.None)]
    [InlineData(MutationOperationPhase.Reverted, false, InterruptedMutationAction.None)]
    public void ClassifyInterruptedAction_CoversEveryDurablePhase(
        MutationOperationPhase phase,
        bool ownerActive,
        InterruptedMutationAction expected)
    {
        Assert.Equal(expected, MutationLedgerService.ClassifyInterruptedAction(phase, ownerActive));
    }

    [Theory]
    [InlineData(MutationOperationPhase.Prepared, true)]
    [InlineData(MutationOperationPhase.Applied, true)]
    [InlineData(MutationOperationPhase.RebootPending, true)]
    [InlineData(MutationOperationPhase.Verified, true)]
    [InlineData(MutationOperationPhase.Reverted, false)]
    public void ShouldReuseBaseline_PreservesFirstCleanStateUntilRevert(
        MutationOperationPhase phase,
        bool expected)
    {
        var ledger = CreateLedger("baseline", phase);
        Assert.Equal(expected, MutationLedgerService.ShouldReuseBaseline(ledger));
    }

    [Theory]
    [InlineData(MutationOperationPhase.Prepared, InterruptedMutationAction.RestoreOriginalState, 1)]
    [InlineData(MutationOperationPhase.Applied, InterruptedMutationAction.RestoreOriginalState, 1)]
    [InlineData(MutationOperationPhase.RebootPending, InterruptedMutationAction.ResumePostRebootVerification, 0)]
    [InlineData(MutationOperationPhase.Verified, InterruptedMutationAction.None, 0)]
    [InlineData(MutationOperationPhase.Reverted, InterruptedMutationAction.None, 0)]
    public void InjectedTermination_AtEveryPhase_IsRecoverableAndIdempotent(
        MutationOperationPhase phase,
        InterruptedMutationAction expectedAction,
        int expectedRestoreCalls)
    {
        var dir = TempDir();
        try
        {
            var ledger = CreateLedger("terminated", phase);
            Assert.True(MutationLedgerService.SaveForTest(dir, ledger, null, out var saveError), saveError);
            int restoreCalls = 0;
            long simulatedRegistryValue = 1;

            var first = MutationLedgerService.RecoverInterrupted(
                dir,
                durable =>
                {
                    restoreCalls++;
                    simulatedRegistryValue = durable.Baseline.RegistryValues.Single().IntegerData!.Value;
                    return MutationRestoreResult.Succeeded;
                },
                _ => false);

            Assert.True(first.Success);
            Assert.Equal(expectedAction, first.Action);
            Assert.Equal(expectedRestoreCalls, restoreCalls);
            Assert.Equal(expectedRestoreCalls == 1 ? 7 : 1, simulatedRegistryValue);

            var second = MutationLedgerService.RecoverInterrupted(
                dir,
                _ =>
                {
                    restoreCalls++;
                    return MutationRestoreResult.Succeeded;
                },
                _ => false);

            Assert.True(second.Success);
            Assert.Equal(expectedRestoreCalls, restoreCalls);
            if (phase is MutationOperationPhase.Prepared or MutationOperationPhase.Applied)
            {
                Assert.Equal(InterruptedMutationAction.None, second.Action);
                Assert.Equal(MutationOperationPhase.Reverted, MutationLedgerService.Load(dir)!.Phase);
            }
        }
        finally
        {
            try { Directory.Delete(dir, recursive: true); } catch { }
        }
    }

    [Fact]
    public void AtomicPublish_FaultBeforeReplace_PreservesPreviousLedger()
    {
        var dir = TempDir();
        try
        {
            var original = CreateLedger("original", MutationOperationPhase.Prepared);
            Assert.True(MutationLedgerService.SaveForTest(dir, original, null, out var firstError), firstError);

            var replacement = CreateLedger("replacement", MutationOperationPhase.Applied);
            Assert.False(MutationLedgerService.SaveForTest(
                dir,
                replacement,
                _ => throw new IOException("injected termination before atomic replace"),
                out var error));
            Assert.Contains("injected termination", error, StringComparison.OrdinalIgnoreCase);

            var loaded = MutationLedgerService.Load(dir);
            Assert.NotNull(loaded);
            Assert.Equal("original", loaded!.OperationId);
            Assert.Equal(MutationOperationPhase.Prepared, loaded.Phase);
            Assert.Empty(Directory.GetFiles(dir, "*.tmp"));
        }
        finally
        {
            try { Directory.Delete(dir, recursive: true); } catch { }
        }
    }

    [Fact]
    public void RegistryValueComparison_DetectsOverwrittenPreexistingValue()
    {
        var original = new RegistryValueBaseline
        {
            KeyPath = "k",
            ValueName = "v",
            Existed = true,
            Kind = (int)Microsoft.Win32.RegistryValueKind.DWord,
            IntegerData = 7
        };
        var overwritten = new RegistryValueBaseline
        {
            KeyPath = "k",
            ValueName = "v",
            Existed = true,
            Kind = (int)Microsoft.Win32.RegistryValueKind.DWord,
            IntegerData = 1
        };

        Assert.True(MutationLedgerService.RegistryValuesEqual(original, original));
        Assert.False(MutationLedgerService.RegistryValuesEqual(original, overwritten));
    }

    [Fact]
    public void PhaseTransition_RefusesToMoveBackward()
    {
        var dir = TempDir();
        try
        {
            var ledger = CreateLedger("phase", MutationOperationPhase.RebootPending);
            Assert.True(MutationLedgerService.SaveForTest(dir, ledger, null, out var error), error);

            Assert.False(MutationLedgerService.MarkApplied(dir, ledger.OperationId));
            Assert.Equal(MutationOperationPhase.RebootPending, MutationLedgerService.Load(dir)!.Phase);
        }
        finally
        {
            try { Directory.Delete(dir, recursive: true); } catch { }
        }
    }

    [Fact]
    public void CorruptLedger_FailsClosedWithoutInvokingRestore()
    {
        var dir = TempDir();
        Directory.CreateDirectory(dir);
        try
        {
            File.WriteAllText(MutationLedgerService.LedgerPath(dir), "{ truncated");
            int restoreCalls = 0;

            var result = MutationLedgerService.RecoverInterrupted(
                dir,
                _ =>
                {
                    restoreCalls++;
                    return MutationRestoreResult.Succeeded;
                },
                _ => false);

            Assert.False(result.Success);
            Assert.Equal(InterruptedMutationAction.RestoreOriginalState, result.Action);
            Assert.Equal(0, restoreCalls);
            Assert.Contains("unreadable", result.Summary, StringComparison.OrdinalIgnoreCase);
            Assert.Equal("{ truncated", File.ReadAllText(MutationLedgerService.LedgerPath(dir)));
        }
        finally
        {
            try { Directory.Delete(dir, recursive: true); } catch { }
        }
    }

    [Fact]
    public void CorruptPrimary_LoadsValidatedAtomicReplacementBackup()
    {
        var dir = TempDir();
        try
        {
            var original = CreateLedger("original", MutationOperationPhase.Applied);
            var replacement = CreateLedger("replacement", MutationOperationPhase.RebootPending);
            Assert.True(MutationLedgerService.SaveForTest(dir, original, null, out var firstError), firstError);
            Assert.True(MutationLedgerService.SaveForTest(dir, replacement, null, out var secondError), secondError);
            File.WriteAllText(MutationLedgerService.LedgerPath(dir), "{ corrupted primary");

            var recovered = MutationLedgerService.Load(dir);

            Assert.NotNull(recovered);
            Assert.Equal("original", recovered!.OperationId);
            Assert.Equal(MutationOperationPhase.Applied, recovered.Phase);
        }
        finally
        {
            try { Directory.Delete(dir, recursive: true); } catch { }
        }
    }

    [Fact]
    public void AbortFeatureStoreBeforeMutation_PersistsNoTouchBeforeResumingProtection()
    {
        var dir = TempDir();
        try
        {
            var ledger = CreateLedger("busy", MutationOperationPhase.Prepared);
            ledger.Kind = MutationOperationKind.FeatureStoreFallback;
            ledger.FeatureStoreTouched = true;
            ledger.BitLockerSuspensionPlanned = true;
            Assert.True(MutationLedgerService.SaveForTest(dir, ledger, null, out var error), error);
            var resumeCalls = 0;

            var result = MutationLedgerService.AbortFeatureStoreBeforeMutation(
                dir,
                ledger.OperationId,
                () =>
                {
                    resumeCalls++;
                    var durable = MutationLedgerService.Load(dir);
                    Assert.NotNull(durable);
                    Assert.False(durable!.FeatureStoreTouched);
                    Assert.Equal(MutationOperationPhase.Prepared, durable.Phase);
                    return new BitLockerNativeResult(true, "resumed");
                });

            Assert.True(result.Success);
            Assert.Equal(1, resumeCalls);
            var terminal = MutationLedgerService.Load(dir);
            Assert.NotNull(terminal);
            Assert.Equal(MutationOperationPhase.Verified, terminal!.Phase);
            Assert.False(terminal.FeatureStoreTouched);
            Assert.False(terminal.BitLockerSuspensionPlanned);
            Assert.Equal(0, terminal.OwnerProcessId);
        }
        finally
        {
            try { Directory.Delete(dir, recursive: true); } catch { }
        }
    }

    [Fact]
    public void AbortFeatureStoreBeforeMutation_ResumeFailureLeavesRecoverablePreparedLedger()
    {
        var dir = TempDir();
        try
        {
            var ledger = CreateLedger("resume-failed", MutationOperationPhase.Prepared);
            ledger.Kind = MutationOperationKind.FeatureStoreFallback;
            ledger.FeatureStoreTouched = true;
            ledger.BitLockerSuspensionPlanned = true;
            Assert.True(MutationLedgerService.SaveForTest(dir, ledger, null, out var error), error);

            var result = MutationLedgerService.AbortFeatureStoreBeforeMutation(
                dir,
                ledger.OperationId,
                () => new BitLockerNativeResult(false, "provider unavailable"));

            Assert.False(result.Success);
            Assert.Contains("resume failed", result.Failures.Single(), StringComparison.OrdinalIgnoreCase);
            var recoverable = MutationLedgerService.Load(dir);
            Assert.NotNull(recoverable);
            Assert.Equal(MutationOperationPhase.Prepared, recoverable!.Phase);
            Assert.False(recoverable.FeatureStoreTouched);
            Assert.True(recoverable.BitLockerSuspensionPlanned);
        }
        finally
        {
            try { Directory.Delete(dir, recursive: true); } catch { }
        }
    }

    [Fact]
    public void ReusingAFallbackBaseline_KeepsTheFeatureStoreRestoreObligation()
    {
        // Apply the FeatureStore fallback, then apply again (a re-apply, or the persistence guard
        // re-arming). The second operation reuses the first clean baseline — the only record of the
        // pre-fallback configuration — but recomputed FeatureStoreTouched from its own kind, so it
        // came out false. Removal then skipped the FeatureStore restore and still reported
        // "exact pre-mutation state restored and verified" while the IDs stayed enabled.
        var dir = TempDir();
        try
        {
            var prior = CreateLedger("fallback", MutationOperationPhase.RebootPending);
            prior.Kind = MutationOperationKind.FeatureStoreFallback;
            prior.FeatureStoreTouched = true;
            Assert.True(MutationLedgerService.SaveForTest(dir, prior, null, out var error), error);
            Assert.True(MutationLedgerService.ShouldReuseBaseline(prior));

            var prepared = MutationLedgerService.PrepareRegistryPatch(
                dir, PatchProfile.Safe, includeServerKey: false, ["735209102"]);

            Assert.True(prepared.Success, prepared.Summary);
            Assert.True(
                prepared.Ledger!.FeatureStoreTouched,
                "A re-apply that reuses a live fallback's baseline must inherit its FeatureStore restore obligation.");
        }
        finally
        {
            try { Directory.Delete(dir, recursive: true); } catch { }
        }
    }

    [Fact]
    public void AFreshBaselineAfterRevert_DoesNotInheritAStaleFeatureStoreFlag()
    {
        // The mirror of the above: once the prior operation is Reverted the baseline is recaptured
        // from a clean machine, so the obligation is genuinely gone and must not be carried forward.
        var dir = TempDir();
        try
        {
            var prior = CreateLedger("reverted", MutationOperationPhase.Reverted);
            prior.Kind = MutationOperationKind.FeatureStoreFallback;
            prior.FeatureStoreTouched = true;
            Assert.True(MutationLedgerService.SaveForTest(dir, prior, null, out var error), error);
            Assert.False(MutationLedgerService.ShouldReuseBaseline(prior));

            var prepared = MutationLedgerService.PrepareRegistryPatch(
                dir, PatchProfile.Safe, includeServerKey: false, ["735209102"]);

            Assert.True(prepared.Success, prepared.Summary);
            Assert.False(prepared.Ledger!.FeatureStoreTouched);
        }
        finally
        {
            try { Directory.Delete(dir, recursive: true); } catch { }
        }
    }

    private static MutationOperationLedger CreateLedger(string operationId, MutationOperationPhase phase) => new()
    {
        OperationId = operationId,
        Kind = MutationOperationKind.RegistryPatch,
        Phase = phase,
        CreatedUtc = "2026-07-14T00:00:00.0000000Z",
        UpdatedUtc = "2026-07-14T00:00:00.0000000Z",
        Baseline = new MutationBaseline
        {
            SafeBoot = new SafeBootJournal { CapturedUtc = "2026-07-14T00:00:00.0000000Z" },
            RegistryValues =
            [
                new RegistryValueBaseline
                {
                    KeyPath = "test",
                    ValueName = "value",
                    Existed = true,
                    Kind = (int)Microsoft.Win32.RegistryValueKind.DWord,
                    IntegerData = 7
                }
            ]
        }
    };

    [Fact]
    public void TryLoad_WhileAnotherThreadHoldsTheLedgerLock_GivesUpWithinTheTimeout()
    {
        var dir = TempDir();
        using var holding = new ManualResetEventSlim();
        using var release = new ManualResetEventSlim();
        var holder = new Thread(() =>
        {
            using var mutex = new Mutex(initiallyOwned: false, MutationLedgerService.LedgerMutexName);
            try { mutex.WaitOne(); } catch (AbandonedMutexException) { }
            holding.Set();
            release.Wait();
            mutex.ReleaseMutex();
        });
        holder.Start();
        holding.Wait(cancellationToken: TestContext.Current.CancellationToken);
        try
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            bool held = MutationLedgerService.TryLoad(dir, TimeSpan.FromMilliseconds(250), out var ledger);
            sw.Stop();

            Assert.False(held);
            Assert.Null(ledger);
            Assert.InRange(sw.Elapsed, TimeSpan.FromMilliseconds(200), TimeSpan.FromSeconds(10));
        }
        finally
        {
            release.Set();
            holder.Join();
        }
    }

    [Fact]
    public void TryLoad_WhenTheLockIsFree_ReadsTheLedgerAndTellsNoLedgerFromLocked()
    {
        var dir = TempDir();
        try
        {
            var ledger = CreateLedger("free", MutationOperationPhase.Verified);
            Assert.True(MutationLedgerService.SaveForTest(dir, ledger, null, out var saveError), saveError);

            Assert.True(MutationLedgerService.TryLoad(dir, TimeSpan.FromSeconds(5), out var loaded));
            Assert.Equal("free", loaded!.OperationId);

            Assert.True(MutationLedgerService.TryLoad(TempDir(), TimeSpan.FromSeconds(5), out var none));
            Assert.Null(none);
        }
        finally { try { Directory.Delete(dir, true); } catch { } }
    }

    [Fact]
    public void TryLoad_LedgerFileThatCannotBeRead_IsNotReportedAsNoLedger()
    {
        var dir = TempDir();
        try
        {
            Directory.CreateDirectory(dir);
            File.WriteAllText(MutationLedgerService.LedgerPath(dir), "{ not json");

            Assert.False(MutationLedgerService.TryLoad(dir, TimeSpan.FromSeconds(5), out var ledger));
            Assert.Null(ledger);
        }
        finally { try { Directory.Delete(dir, true); } catch { } }
    }

    [Fact]
    public void RestoreOriginalState_WhileAnotherLiveProcessOwnsTheOperation_RefusesAndTouchesNothing()
    {
        var dir = TempDir();
        try
        {
            var ledger = CreateLedger("in-flight", MutationOperationPhase.Applied);
            ledger.OwnerProcessId = Environment.ProcessId + 100_000;   // some other process
            ledger.OwnerProcessStartedUtc = DateTime.UtcNow.ToString("O", System.Globalization.CultureInfo.InvariantCulture);
            Assert.True(MutationLedgerService.SaveForTest(dir, ledger, null, out var saveError), saveError);
            int restoreCalls = 0;
            var log = new List<string>();

            var result = MutationLedgerService.RestoreOriginalState(
                dir, (_, _) => { restoreCalls++; return MutationRestoreResult.Succeeded; }, _ => true, log.Add);

            Assert.False(result.Success);
            Assert.True(result.NothingChanged);
            Assert.Equal(0, restoreCalls);
            var reason = Assert.Single(result.Failures);
            Assert.Contains("still running in process", reason, StringComparison.Ordinal);
            Assert.Contains(log, line => line.StartsWith("[LEDGER] Mutation operation in-flight is still running", StringComparison.Ordinal));
            Assert.Equal(MutationOperationPhase.Applied, MutationLedgerService.Load(dir)!.Phase);
        }
        finally { try { Directory.Delete(dir, true); } catch { } }
    }

    [Theory]
    [InlineData(true, true)]     // the owner rolling back its own apply
    [InlineData(false, false)]   // the owner died: an interrupted apply, and restore is the right move
    public void RestoreOriginalState_OwnerIsThisProcessOrGone_Restores(bool ownerIsThisProcess, bool ownerActive)
    {
        var dir = TempDir();
        try
        {
            var ledger = CreateLedger("mine", MutationOperationPhase.Applied);
            ledger.OwnerProcessId = ownerIsThisProcess ? Environment.ProcessId : Environment.ProcessId + 100_000;
            ledger.OwnerProcessStartedUtc = DateTime.UtcNow.ToString("O", System.Globalization.CultureInfo.InvariantCulture);
            Assert.True(MutationLedgerService.SaveForTest(dir, ledger, null, out var saveError), saveError);
            int restoreCalls = 0;

            var result = MutationLedgerService.RestoreOriginalState(
                dir, (_, _) => { restoreCalls++; return MutationRestoreResult.Succeeded; }, _ => ownerActive, null);

            Assert.True(result.Success);
            Assert.False(result.NothingChanged);
            Assert.Equal(1, restoreCalls);
            Assert.Equal(MutationOperationPhase.Reverted, MutationLedgerService.Load(dir)!.Phase);
        }
        finally { try { Directory.Delete(dir, true); } catch { } }
    }

    [Fact]
    public void InFlightElsewhere_OnlyWhileAnotherLiveProcessIsBetweenPrepareAndReboot()
    {
        var ledger = CreateLedger("x", MutationOperationPhase.RebootPending);
        ledger.OwnerProcessId = 4242;
        Assert.Null(MutationLedgerService.InFlightElsewhere(ledger, _ => true, currentProcessId: 1));

        ledger.Phase = MutationOperationPhase.Prepared;
        Assert.NotNull(MutationLedgerService.InFlightElsewhere(ledger, _ => true, currentProcessId: 1));
        Assert.Null(MutationLedgerService.InFlightElsewhere(ledger, _ => true, currentProcessId: 4242));
        Assert.Null(MutationLedgerService.InFlightElsewhere(ledger, _ => false, currentProcessId: 1));

        ledger.Phase = MutationOperationPhase.Verified;
        Assert.Null(MutationLedgerService.InFlightElsewhere(ledger, _ => true, currentProcessId: 1));
    }

    private static string TempDir() =>
        Path.Combine(Path.GetTempPath(), "NVMeDriverPatcher.Ledger." + Guid.NewGuid().ToString("N"));
}
