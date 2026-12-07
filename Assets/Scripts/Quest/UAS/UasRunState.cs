using System;
using System.Collections.Generic;

namespace GameDevelopmentProject.Quest.Uas
{
    internal enum UasPhase
    {
        Uts,
        AwaitEntry,
        Evidence,
        Diagnostics,
        Machinery,
        Report,
        Craft,
        RescueReturn,
        RescueEncounter,
        Ending,
        Completed
    }
    internal enum UasBackupResult { WrongPhase, MissingEvidence, IncompatibleHardware, MissingPhysicalValidation, Accepted }
    internal enum UasModuleResult { WrongPhase, ManualRequired, Duplicate, Reset, Activated, Stabilized }

    [Flags]
    internal enum UasEvidence
    {
        None = 0,
        Dashboard = 1,
        Logs = 2,
        RecoveryManual = 4,
        Gauge = 8,
        All = Dashboard | Logs | RecoveryManual | Gauge
    }

    internal enum UasBackupId { V17, V18, V19, V20 }
    internal enum UasModule { M01 = 1, M02, M03 }

    internal readonly struct UasBackupRecord
    {
        public readonly UasBackupId Id;
        public readonly string Version;
        public readonly bool CurrentHardware;
        public readonly bool PassedPhysicalValidation;
        public readonly string ValidationLabel;

        public UasBackupRecord(UasBackupId id, string version, bool currentHardware, bool passed, string validationLabel)
        {
            Id = id;
            Version = version;
            CurrentHardware = currentHardware;
            PassedPhysicalValidation = passed;
            ValidationLabel = validationLabel;
        }
    }

    internal sealed class UasRunState
    {
        public static readonly System.Collections.Generic.IReadOnlyList<UasBackupRecord> Backups =
            Array.AsReadOnly(new[]
            {
                new UasBackupRecord(UasBackupId.V17, "v1.7", false, true, "Passed"),
                new UasBackupRecord(UasBackupId.V18, "v1.8", true, true, "Passed"),
                new UasBackupRecord(UasBackupId.V19, "v1.9", true, false, "Incomplete"),
                new UasBackupRecord(UasBackupId.V20, "v2.0", true, false, "Simulation only")
            });

        public UasPhase Phase { get; private set; }
        public UasEvidence Evidence { get; private set; }
        public bool MachineryManualRead { get; private set; }
        public int ActiveModules { get; private set; }
        public bool NotebookRead { get; private set; }
        public bool AntidoteCrafted { get; private set; }
        public int CollectedSamples { get; private set; }

        private readonly HashSet<UasQuestItem> questItems = new HashSet<UasQuestItem>();

        public bool HasItem(UasQuestItem item) => questItems.Contains(item);

        public bool CompleteUts()
        {
            if (Phase != UasPhase.Uts) return false;
            Phase = UasPhase.AwaitEntry;
            return true;
        }

        public bool EnterControlRoom()
        {
            if (Phase != UasPhase.AwaitEntry) return false;
            Phase = UasPhase.Evidence;
            return true;
        }

        public bool Inspect(UasEvidence source)
        {
            if (Phase != UasPhase.Evidence || (Evidence & source) == source) return false;
            if (source != UasEvidence.Dashboard && source != UasEvidence.Logs &&
                source != UasEvidence.RecoveryManual && source != UasEvidence.Gauge) return false;

            Evidence |= source;
            return true;
        }

        public UasBackupResult ExecuteBackup(UasBackupId backupId)
        {
            if (Phase != UasPhase.Evidence) return UasBackupResult.WrongPhase;
            if (Evidence != UasEvidence.All) return UasBackupResult.MissingEvidence;

            foreach (UasBackupRecord backup in Backups)
            {
                if (backup.Id != backupId) continue;
                if (!backup.CurrentHardware) return UasBackupResult.IncompatibleHardware;
                if (!backup.PassedPhysicalValidation) return UasBackupResult.MissingPhysicalValidation;

                Phase = UasPhase.Diagnostics;
                return UasBackupResult.Accepted;
            }

            return UasBackupResult.WrongPhase;
        }

        public bool RunDiagnostics()
        {
            if (Phase != UasPhase.Diagnostics) return false;
            Phase = UasPhase.Machinery;
            return true;
        }

        public bool InspectMachineryManual()
        {
            if (Phase != UasPhase.Machinery || MachineryManualRead) return false;
            MachineryManualRead = true;
            return true;
        }

        public UasModuleResult ActivateModule(UasModule module)
        {
            if (Phase != UasPhase.Machinery) return UasModuleResult.WrongPhase;
            if (!MachineryManualRead) return UasModuleResult.ManualRequired;

            int moduleNumber = (int)module;
            if (moduleNumber < 1 || moduleNumber > 3) return UasModuleResult.WrongPhase;
            if (moduleNumber <= ActiveModules) return UasModuleResult.Duplicate;
            if (moduleNumber != ActiveModules + 1)
            {
                ActiveModules = 0;
                return UasModuleResult.Reset;
            }

            ActiveModules++;
            if (ActiveModules < 3) return UasModuleResult.Activated;

            Phase = UasPhase.Report;
            return UasModuleResult.Stabilized;
        }

        public bool ResetModules()
        {
            if (Phase != UasPhase.Machinery || !MachineryManualRead || ActiveModules == 0) return false;
            ActiveModules = 0;
            return true;
        }

        public bool ReadEmergencyReport()
        {
            if (Phase != UasPhase.Report) return false;
            Phase = UasPhase.Craft;
            return true;
        }

        public bool ReadNotebook()
        {
            if (Phase != UasPhase.Craft || NotebookRead) return false;
            NotebookRead = true;
            return true;
        }

        public bool CanCollect(UasQuestItem item)
        {
            if (Phase != UasPhase.Craft || HasItem(item)) return false;
            return UasQuestItems.IsSample(item) || item == UasQuestItem.DeliveryDevice ||
                (item == UasQuestItem.Antidote && AntidoteCrafted);
        }

        public bool Collect(UasQuestItem item)
        {
            if (!CanCollect(item)) return false;
            questItems.Add(item);
            if (UasQuestItems.IsSample(item)) CollectedSamples++;
            if (HasItem(UasQuestItem.Antidote) && HasItem(UasQuestItem.DeliveryDevice))
                Phase = UasPhase.RescueReturn;
            return true;
        }

        public UasSynthesisResult Synthesize(IReadOnlyList<UasQuestItem> selected)
        {
            if (Phase != UasPhase.Craft || AntidoteCrafted) return UasSynthesisResult.Unavailable;
            if (!NotebookRead) return UasSynthesisResult.NotebookRequired;
            if (selected == null || selected.Count != 3) return UasSynthesisResult.InvalidSelection;

            bool hasBase = false;
            bool hasNeutralizer = false;
            bool hasStabilizer = false;
            foreach (UasQuestItem item in selected)
            {
                if (!HasItem(item)) return UasSynthesisResult.InvalidSelection;
                switch (item)
                {
                    case UasQuestItem.SampleA: hasBase = true; break;
                    case UasQuestItem.SampleC: hasNeutralizer = true; break;
                    case UasQuestItem.SampleE: hasStabilizer = true; break;
                }
            }

            if (!hasBase || !hasNeutralizer || !hasStabilizer) return UasSynthesisResult.IncompatibleSamples;
            AntidoteCrafted = true;
            return UasSynthesisResult.Crafted;
        }

        public bool BeginRescue()
        {
            if (Phase != UasPhase.RescueReturn || !HasItem(UasQuestItem.Antidote) ||
                !HasItem(UasQuestItem.DeliveryDevice)) return false;
            Phase = UasPhase.RescueEncounter;
            return true;
        }

        public bool DeliverAntidote()
        {
            if (Phase != UasPhase.RescueEncounter || !HasItem(UasQuestItem.DeliveryDevice) ||
                !questItems.Remove(UasQuestItem.Antidote)) return false;
            Phase = UasPhase.Ending;
            return true;
        }

        public bool CompleteMission()
        {
            if (Phase != UasPhase.Ending) return false;
            Phase = UasPhase.Completed;
            return true;
        }
    }
}
