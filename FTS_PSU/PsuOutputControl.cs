using OpenTap;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;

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
        public GenericPsu Psu
        {
            get => _psu;
            set
            {
                _psu = value;
                _cc  = null;
                OnPropertyChanged(nameof(AvailableChannels));
                OnPropertyChanged(nameof(IsMultiChannel));
            }
        }

        private PsuCommonCommands _cc;
        private PsuCommonCommands CC =>
            _cc ??= PsuScpiRepository.GetDefinition(_psu?.Model)?.CommonCommands;
        #endregion

        #region Visibility helpers
        [Browsable(false)]
        public bool IsMultiChannel =>
            !string.IsNullOrEmpty(CC?.ChannelSelectCommand) &&
            PsuScpiRepository.GetChannels(_psu?.Model).Count() > 1;

        [Browsable(false)]
        public IEnumerable<string> AvailableChannels =>
            PsuScpiRepository.GetChannels(_psu?.Model).Select(c => c.Name).Prepend("(default)");
        #endregion

        #region Properties

        [Display("Channel", Group: "Setup", Order: 2,
            Description: "Output channel to control. Leave '(default)' for single-output models.")]
        [EnabledIf(nameof(IsMultiChannel), true, HideIfDisabled = true)]
        [AvailableValues(nameof(AvailableChannels))]
        public string ChannelName { get; set; } = "(default)";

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

            var def = PsuScpiRepository.GetDefinition(Psu.Model)
                ?? throw new Exception($"No definition found for model '{Psu.Model}'.");

            var cc = def.CommonCommands;

            // Channel select for multi-output
            if (IsMultiChannel && ChannelName != "(default)")
            {
                var ch = def.Channels.FirstOrDefault(c => c.Name == ChannelName);
                if (ch != null) Psu.SelectChannel(ch.ScpiValue);
            }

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

            // For models that embed channel in the output command (e.g. "OUTP {Channel},ON")
            if (IsMultiChannel && ChannelName != "(default)")
            {
                var ch = def.Channels.FirstOrDefault(c => c.Name == ChannelName);
                if (ch != null) cmd = cmd.Replace("{Channel}", ch.ScpiValue);
            }

            Log.Info($"Output → {OutputState}");
            Psu.ExecuteCommand(cmd, expectQuery: false);
            Psu.OutputEnabled = enabling;

            // Verify
            if (VerifyState && !string.IsNullOrEmpty(cc.OutputQuery))
            {
                string query = cc.OutputQuery;
                if (IsMultiChannel && ChannelName != "(default)")
                {
                    var ch = def.Channels.FirstOrDefault(c => c.Name == ChannelName);
                    if (ch != null) query = query.Replace("{Channel}", ch.ScpiValue);
                }

                TapThread.Sleep(150);
                string actual = Psu.ExecuteCommand(query, expectQuery: true) ?? "";
                bool match = ScpiHelper.ValuesMatch(expected, actual,
                    cc.ValidationTolerance);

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
