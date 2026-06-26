using OpenTap;
using System;
using System.ComponentModel;

namespace FTS_PSU
{
    [Display("PSU Protection", Groups: new[] { "FTS_PSU" },
        Description: "Configures Over-Voltage (OVP) and Over-Current (OCP) protection. " +
                     "Parameters are context-aware — only shown if defined in the instrument XML.")]
    public class PsuProtection : BasePsuTestStep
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
                OnPropertyChanged(nameof(IsOvpLevelSupported));
                OnPropertyChanged(nameof(IsOvpStateSupported));
                OnPropertyChanged(nameof(IsOcpLevelSupported));
                OnPropertyChanged(nameof(IsOcpStateSupported));
            }
        }

        private PsuCommonCommands _cc;
        private PsuCommonCommands CC =>
            _cc ??= PsuScpiRepository.GetDefinition(_psu?.Model)?.CommonCommands;
        #endregion

        #region Visibility helpers
        [Browsable(false)] public bool IsOvpLevelSupported => !string.IsNullOrEmpty(CC?.OvpLevelCommand);
        [Browsable(false)] public bool IsOvpStateSupported => !string.IsNullOrEmpty(CC?.OvpStateOnCmd);
        [Browsable(false)] public bool IsOcpLevelSupported => !string.IsNullOrEmpty(CC?.OcpLevelCommand);
        [Browsable(false)] public bool IsOcpStateSupported => !string.IsNullOrEmpty(CC?.OcpStateOnCmd);
        #endregion

        #region Properties

        // ── OVP ───────────────────────────────────────────────────────────────
        [Display("OVP State", Group: "Over-Voltage Protection", Order: 2,
            Description: "Enable or disable Over-Voltage Protection.")]
        [EnabledIf(nameof(IsOvpStateSupported), true, HideIfDisabled = true)]
        [AvailableValues(nameof(ProtectionStates))]
        public string OvpState { get; set; } = "No Change";

        [Display("OVP Level (V)", Group: "Over-Voltage Protection", Order: 2.1,
            Description: "Over-voltage trip level in volts.")]
        [EnabledIf(nameof(IsOvpLevelSupported), true, HideIfDisabled = true)]
        [Unit("V")]
        public double OvpLevel { get; set; } = 7.0;

        [Display("Set OVP Level", Group: "Over-Voltage Protection", Order: 2.2,
            Description: "Enable to program the OVP level.")]
        [EnabledIf(nameof(IsOvpLevelSupported), true, HideIfDisabled = true)]
        public bool SetOvpLevel { get; set; } = false;

        // ── OCP ───────────────────────────────────────────────────────────────
        [Display("OCP State", Group: "Over-Current Protection", Order: 3,
            Description: "Enable or disable Over-Current Protection.")]
        [EnabledIf(nameof(IsOcpStateSupported), true, HideIfDisabled = true)]
        [AvailableValues(nameof(ProtectionStates))]
        public string OcpState { get; set; } = "No Change";

        [Display("OCP Level (A)", Group: "Over-Current Protection", Order: 3.1,
            Description: "Over-current trip level in amperes.")]
        [EnabledIf(nameof(IsOcpLevelSupported), true, HideIfDisabled = true)]
        [Unit("A")]
        public double OcpLevel { get; set; } = 2.0;

        [Display("Set OCP Level", Group: "Over-Current Protection", Order: 3.2)]
        [EnabledIf(nameof(IsOcpLevelSupported), true, HideIfDisabled = true)]
        public bool SetOcpLevel { get; set; } = false;

        [Browsable(false)]
        public string[] ProtectionStates => new[] { "No Change", "Enable", "Disable" };

        #endregion

        #region Run
        public override void Run()
        {
            if (Psu == null) throw new ArgumentNullException("PSU instrument not assigned.");

            var def = PsuScpiRepository.GetDefinition(Psu.Model)
                ?? throw new Exception($"No definition found for model '{Psu.Model}'.");

            var cc  = def.CommonCommands;
            bool ok = true;

            // OVP State
            if (OvpState != "No Change" && IsOvpStateSupported)
            {
                string cmd = OvpState == "Enable" ? cc.OvpStateOnCmd : cc.OvpStateOffCmd;
                Log.Info($"OVP State -> {OvpState}");
                Psu.ExecuteCommand(cmd, expectQuery: false);
            }

            // OVP Level
            if (SetOvpLevel && IsOvpLevelSupported)
            {
                string cmd = cc.OvpLevelCommand.Replace("{Value}",
                    OvpLevel.ToString("G", System.Globalization.CultureInfo.InvariantCulture));
                ok &= Psu.ScpiCommandValidated(cmd, cc.OvpLevelQuery,
                    OvpLevel.ToString("G", System.Globalization.CultureInfo.InvariantCulture));
            }

            // OCP State
            if (OcpState != "No Change" && IsOcpStateSupported)
            {
                string cmd = OcpState == "Enable" ? cc.OcpStateOnCmd : cc.OcpStateOffCmd;
                Log.Info($"OCP State -> {OcpState}");
                Psu.ExecuteCommand(cmd, expectQuery: false);
            }

            // OCP Level
            if (SetOcpLevel && IsOcpLevelSupported)
            {
                string cmd = cc.OcpLevelCommand.Replace("{Value}",
                    OcpLevel.ToString("G", System.Globalization.CultureInfo.InvariantCulture));
                ok &= Psu.ScpiCommandValidated(cmd, cc.OcpLevelQuery,
                    OcpLevel.ToString("G", System.Globalization.CultureInfo.InvariantCulture));
            }

            UpgradeVerdict(ok ? Verdict.Pass : Verdict.Fail);
        }
        #endregion
    }
}
