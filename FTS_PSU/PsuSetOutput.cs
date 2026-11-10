using OpenTap;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Xml.Serialization;

namespace FTS_PSU
{
    [Display("PSU Set Output", Groups: new[] { "FTS_PSU" },
        Description: "Sets voltage and/or current limit on one PSU channel. " +
                     "For multi-output models (E3631A, DP821) select the channel. " +
                     "Each parameter can be individually enabled or disabled.")]
    public class PsuSetOutput : BasePsuTestStep
    {
        private const string NoRangeChange = "(no change)";

        #region PSU property + cache
        private GenericPsu _psu;

        [Display("PSU", Group: "Hardware", Order: 1,
            Description: "Reference to the Basic PSU instrument to configure.")]
        public override GenericPsu Psu
        {
            get => _psu;
            set
            {
                _psu = value;
                _cc = null;
                OnPropertyChanged(nameof(AvailableChannels));
                OnPropertyChanged(nameof(IsMultiChannel));
                OnPropertyChanged(nameof(IsVoltageSupported));
                OnPropertyChanged(nameof(IsCurrentSupported));
                OnPropertyChanged(nameof(IsVoltageRangeSupported));
                OnPropertyChanged(nameof(AvailableVoltageRanges));
            }
        }

        private PsuCommonCommands _cc;
        private PsuCommonCommands CC =>
            _cc ??= PsuScpiRepository.GetDefinition(_psu?.Model)?.CommonCommands;
        #endregion

        #region Visibility helpers
        [Browsable(false)]
        public bool IsVoltageSupported => !string.IsNullOrEmpty(CC?.VoltageCommand);

        [Browsable(false)]
        public bool IsCurrentSupported => !string.IsNullOrEmpty(CC?.CurrentCommand);

        [Browsable(false)]
        public bool IsVoltageRangeSupported =>
            PsuScpiRepository.GetVoltageRanges(_psu?.Model).Any();

        [Browsable(false)]
        public IEnumerable<string> AvailableVoltageRanges =>
            PsuScpiRepository.GetVoltageRanges(_psu?.Model)
                .Select(r => r.Name)
                .Prepend(NoRangeChange);
        #endregion

        #region Properties

        // The Channel property (ChannelName / ChannelAlias) comes from BasePsuTestStep

        // ── Range ─────────────────────────────────────────────────────────────
        [Display("Set Voltage Range", Group: "Range", Order: 2.2,
            Description: "Enable to select the voltage range before programming voltage.")]
        [EnabledIf(nameof(IsVoltageRangeSupported), true, HideIfDisabled = true)]
        public bool SetVoltageRange { get; set; } = false;

        // Stored in the TapPlan: PSU-independent alias of the range ("" = no change)
        [Browsable(false)] public string VoltageRangeAlias { get; set; } = "";

        // Shown in the editor: the range name of the selected PSU (not saved in the TapPlan)
        [Display("Voltage Range", Group: "Range", Order: 2.3,
            Description: "Voltage range to apply. '(no change)' leaves the current range untouched.")]
        [EnabledIf(nameof(SetVoltageRange), true)]
        [EnabledIf(nameof(IsVoltageRangeSupported), true, HideIfDisabled = true)]
        [AvailableValues(nameof(AvailableVoltageRanges))]
        [Browsable(true)] // XmlIgnore hides a setting from the editor unless Browsable(true) is explicit
        [XmlIgnore]
        public string VoltageRangeName
        {
            get => string.IsNullOrEmpty(VoltageRangeAlias)
                ? NoRangeChange
                : PsuScpiRepository.FindRange(_psu?.Model, VoltageRangeAlias)?.Name ?? VoltageRangeAlias;
            set => VoltageRangeAlias = value == NoRangeChange
                ? ""
                : PsuScpiRepository.ToAlias(PsuScpiRepository.GetVoltageRanges(_psu?.Model), r => r.Name, r => r.Alias, value);
        }

        // ── Voltage ───────────────────────────────────────────────────────────
        [Display("Set Voltage", Group: "Voltage", Order: 3,
            Description: "Enable to program the output voltage.")]
        [EnabledIf(nameof(IsVoltageSupported), true, HideIfDisabled = true)]
        public bool SetVoltage { get; set; } = true;

        [Display("Voltage (V)", Group: "Voltage", Order: 3.1,
            Description: "Output voltage in volts. Valid range depends on the selected channel.")]
        [EnabledIf(nameof(SetVoltage), true)]
        [EnabledIf(nameof(IsVoltageSupported), true, HideIfDisabled = true)]
        [Unit("V")]
        public double Voltage { get; set; } = 5.0;

        // ── Current ───────────────────────────────────────────────────────────
        [Display("Set Current", Group: "Current", Order: 4,
            Description: "Enable to program the current limit.")]
        [EnabledIf(nameof(IsCurrentSupported), true, HideIfDisabled = true)]
        public bool SetCurrent { get; set; } = true;

        [Display("Current Limit (A)", Group: "Current", Order: 4.1,
            Description: "Current limit in amperes.")]
        [EnabledIf(nameof(SetCurrent), true)]
        [EnabledIf(nameof(IsCurrentSupported), true, HideIfDisabled = true)]
        [Unit("A")]
        public double Current { get; set; } = 1.0;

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
            var ch = SelectedChannel;
            if (ch != null && IsMultiChannel) ValidateChannelLimits(ch);

            bool ok = true;

            // Set Voltage Range — before voltage so the range is active when voltage is sent
            if (SetVoltageRange && !string.IsNullOrEmpty(cc.VoltageRangeCommand))
            {
                if (string.IsNullOrEmpty(VoltageRangeAlias))
                {
                    Log.Warning("Set Voltage Range is enabled but no range is selected: range left unchanged.");
                }
                else
                {
                    var range = PsuScpiRepository.FindRange(Psu.Model, VoltageRangeAlias);
                    if (range == null)
                    {
                        Log.Error($"Voltage range '{VoltageRangeAlias}' is not available on {Psu.Model}.");
                        UpgradeVerdict(Verdict.Fail);
                        return;
                    }

                    if (SetVoltage && range.VoltMax > 0 && Voltage > range.VoltMax)
                        Log.Warning($"Voltage {Voltage} V exceeds range {range.Name} max {range.VoltMax} V.");

                    string cmd = cc.VoltageRangeCommand.Replace("{Value}", range.ScpiValue);
                    ok &= Validated(cmd, cc.VoltageRangeQuery, range.ScpiValue);
                }
            }

            // Set Voltage
            if (SetVoltage && !string.IsNullOrEmpty(cc.VoltageCommand))
            {
                string vStr = Voltage.ToString("G", System.Globalization.CultureInfo.InvariantCulture);
                ok &= Validated(cc.VoltageCommand.Replace("{Value}", vStr), cc.VoltageQuery, vStr);
                Psu.ActiveVoltage = Voltage;
            }

            // Set Current
            if (SetCurrent && !string.IsNullOrEmpty(cc.CurrentCommand))
            {
                string iStr = Current.ToString("G", System.Globalization.CultureInfo.InvariantCulture);
                ok &= Validated(cc.CurrentCommand.Replace("{Value}", iStr), cc.CurrentQuery, iStr);
                Psu.ActiveCurrent = Current;
            }

            UpgradeVerdict(ok ? Verdict.Pass : Verdict.Fail);
        }

        private void ValidateChannelLimits(PsuChannel ch)
        {
            if (SetVoltage && ch.VoltMax > 0 && Voltage > ch.VoltMax)
                Log.Warning($"Voltage {Voltage} V exceeds channel {ch.Name} max {ch.VoltMax} V.");
            if (SetCurrent && ch.CurrMax > 0 && Current > ch.CurrMax)
                Log.Warning($"Current {Current} A exceeds channel {ch.Name} max {ch.CurrMax} A.");
        }
        #endregion
    }
}
