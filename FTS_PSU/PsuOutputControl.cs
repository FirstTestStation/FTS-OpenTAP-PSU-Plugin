using OpenTap;
using System;
using System.Collections.Generic;
using System.ComponentModel;

namespace FTS_PSU
{
    [Display("PSU Output Control", Groups: new[] { "FTS_PSU" },
        Description: "Enables or disables the PSU output. " +
                     "For multi-output models select the channel. " +
                     "Optionally queries the instrument to verify the output state.")]
    public class PsuOutputControl : BasePsuTestStep
    {
        #region PSU + cache
        private GenericPsu _psu;

        [Display("PSU", Group: "Hardware", Order: 1)]
        public override GenericPsu Psu
        {
            get => _psu;
            set
            {
                _psu = value;
                OnPropertyChanged(nameof(AvailableChannels));
                OnPropertyChanged(nameof(IsMultiChannel));
            }
        }
        #endregion

        #region Properties

        // The Channel property (ChannelName / ChannelAlias) comes from BasePsuTestStep

        [Display("Output State", Group: "Output Control", Order: 3,
            Description: "Enable or Disable the PSU output.")]
        [AvailableValues(nameof(AvailableStates))]
        public string OutputState { get; set; } = "Enable";

        [Browsable(false)]
        public IEnumerable<string> AvailableStates =>
            new[] { "Enable", "Disable", "No Change" };

        [Display("Verify State", Group: "Output Control", Order: 3.1,
            Description: "Query the instrument after the command to confirm the output state.")]
        public bool VerifyState { get; set; } = true;

        #endregion

        #region Run
        public override void Run()
        {
            if (Psu == null) throw new ArgumentNullException("PSU instrument not assigned.");
            if (!CheckChannel()) return;

            var def = PsuScpiRepository.GetDefinition(Psu.Model)
                ?? throw new Exception($"No definition found for model '{Psu.Model}'.");

            var cc = def.CommonCommands;

            // Select the channel on multi-output models
            PrepareChannel();

            if (OutputState == "No Change")
            {
                UpgradeVerdict(Verdict.Pass);
                return;
            }

            bool enabling = OutputState == "Enable";
            string cmd      = enabling ? cc.OutputOnCommand  : cc.OutputOffCommand;
            string expected = enabling ? (cc.OutputOn ?? "1") : (cc.OutputOff ?? "0");

            if (string.IsNullOrEmpty(cmd))
            {
                Log.Warning($"Output{(enabling ? "On" : "Off")}Command not defined in XML for model '{Psu.Model}'.");
                UpgradeVerdict(Verdict.Inconclusive);
                return;
            }

            Log.Info($"Output → {OutputState}" + (string.IsNullOrEmpty(ChannelAlias) ? "" : $" ({ChannelName})"));

            // {Channel} in the command (e.g. "OUTP {Channel},ON") is replaced by Exec
            Exec(cmd, expectQuery: false);
            Psu.OutputEnabled = enabling;

            // Verify
            if (VerifyState && !string.IsNullOrEmpty(cc.OutputQuery))
            {
                TapThread.Sleep(150);
                string actual = Exec(cc.OutputQuery, expectQuery: true) ?? "";
                bool match = ScpiHelper.ValuesMatch(expected, actual, cc.ValidationTolerance);

                Verdict v = match ? Verdict.Pass : Verdict.Fail;
                PublishString("OutputState", actual, expected, "", v);
                UpgradeVerdict(v);
            }
            else
            {
                UpgradeVerdict(Verdict.Pass);
            }
        }
        #endregion
    }
}
