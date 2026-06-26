using OpenTap;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;

namespace FTS_PSU
{
    [Display("PSU Set Output", Groups: new[] { "FTS_PSU" },
        Description: "Sets voltage and/or current limit on one PSU channel. " +
                     "For multi-output models (E3631A) select the channel first. " +
                     "Each parameter can be individually enabled or disabled.")]
    public class PsuSetOutput : BasePsuTestStep
    {
        #region PSU property + cache
        private GenericPsu _psu;

        [Display("PSU", Group: "Hardware", Order: 1,
            Description: "Reference to the Basic PSU instrument to configure.")]
        public GenericPsu Psu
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
                var available = PsuScpiRepository.GetVoltageRanges(_psu?.Model)
                       .Select(r => r.Name)
                       .Prepend("(no change)")
                       .ToList();

                if (!available.Contains(VoltageRangeName))
                    VoltageRangeName = available.FirstOrDefault() ?? "(no change)";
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
        public bool IsVoltageSupported => !string.IsNullOrEmpty(CC?.VoltageCommand);

        [Browsable(false)]
        public bool IsCurrentSupported => !string.IsNullOrEmpty(CC?.CurrentCommand);

        [Browsable(false)]
        public bool IsVoltageRangeSupported =>
            PsuScpiRepository.GetVoltageRanges(_psu?.Model).Any();

        [Browsable(false)]
        public IEnumerable<string> AvailableChannels =>
            PsuScpiRepository.GetChannels(_psu?.Model)
                .Select(c => c.Name)
                .Prepend("(default)");

        [Browsable(false)]
        public IEnumerable<string> AvailableVoltageRanges =>
            PsuScpiRepository.GetVoltageRanges(_psu?.Model)
                .Select(r => r.Name)
                .Prepend("(no change)");
        #endregion

        #region Properties

        // ── Setup ─────────────────────────────────────────────────────────────
        [Display("Channel", Group: "Setup", Order: 2,
            Description: "Output channel to configure. Leave '(default)' for single-output models.")]
        [EnabledIf(nameof(IsMultiChannel), true, HideIfDisabled = true)]
        [AvailableValues(nameof(AvailableChannels))]
        public string ChannelName { get; set; } = "(default)";

        // ── Range ─────────────────────────────────────────────────────────────
        [Display("Set Voltage Range", Group: "Range", Order: 2.2,
            Description: "Enable to select the voltage range before programming voltage.")]
        [EnabledIf(nameof(IsVoltageRangeSupported), true, HideIfDisabled = true)]
        public bool SetVoltageRange { get; set; } = false;

        [Display("Voltage Range", Group: "Range", Order: 2.3,
            Description: "Voltage range to apply. '(no change)' leaves the current range untouched.")]
        [EnabledIf(nameof(SetVoltageRange), true)]
        [EnabledIf(nameof(IsVoltageRangeSupported), true, HideIfDisabled = true)]
        [AvailableValues(nameof(AvailableVoltageRanges))]
        public string VoltageRangeName { get; set; } = "(no change)";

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

            var def = PsuScpiRepository.GetDefinition(Psu.Model)
                ?? throw new Exception($"No definition found for model '{Psu.Model}'.");

            var cc = def.CommonCommands;

            // Select channel if multi-output
            if (IsMultiChannel && ChannelName != "(default)")
            {
                var ch = def.Channels.FirstOrDefault(c => c.Name == ChannelName);
                if (ch != null)
                {
                    Psu.SelectChannel(ch.ScpiValue);
                    ValidateChannelLimits(ch, cc);
                }
            }

            bool ok = true;

            // Set Voltage Range — before voltage so the range is active when voltage is sent
            if (SetVoltageRange && VoltageRangeName != "(no change)"
                && !string.IsNullOrEmpty(cc.VoltageRangeCommand))
            {
                var range = PsuScpiRepository.GetVoltageRange(Psu.Model, VoltageRangeName)
                    ?? throw new Exception(
                        $"Voltage range '{VoltageRangeName}' not found for model '{Psu.Model}'.");

                if (SetVoltage && range.VoltMax > 0 && Voltage > range.VoltMax)
                    Log.Warning($"Voltage {Voltage} V exceeds range {range.Name} max {range.VoltMax} V.");

                string cmd = cc.VoltageRangeCommand.Replace("{Value}", range.ScpiValue);
                ok &= Psu.ScpiCommandValidated(cmd, cc.VoltageRangeQuery, range.ScpiValue);
            }

            // Set Voltage
            if (SetVoltage && !string.IsNullOrEmpty(cc.VoltageCommand))
            {
                string cmd = cc.VoltageCommand.Replace("{Value}",
                    Voltage.ToString("G", System.Globalization.CultureInfo.InvariantCulture));
                ok &= Psu.ScpiCommandValidated(cmd, cc.VoltageQuery,
                    Voltage.ToString("G", System.Globalization.CultureInfo.InvariantCulture));
                Psu.ActiveVoltage = Voltage;
            }

            // Set Current
            if (SetCurrent && !string.IsNullOrEmpty(cc.CurrentCommand))
            {
                string cmd = cc.CurrentCommand.Replace("{Value}",
                    Current.ToString("G", System.Globalization.CultureInfo.InvariantCulture));
                ok &= Psu.ScpiCommandValidated(cmd, cc.CurrentQuery,
                    Current.ToString("G", System.Globalization.CultureInfo.InvariantCulture));
                Psu.ActiveCurrent = Current;
            }

            UpgradeVerdict(ok ? Verdict.Pass : Verdict.Fail);
        }

        private void ValidateChannelLimits(PsuChannel ch, PsuCommonCommands cc)
        {
            if (SetVoltage && ch.VoltMax > 0 && Voltage > ch.VoltMax)
                Log.Warning($"Voltage {Voltage} V exceeds channel {ch.Name} max {ch.VoltMax} V.");
            if (SetCurrent && ch.CurrMax > 0 && Current > ch.CurrMax)
                Log.Warning($"Current {Current} A exceeds channel {ch.Name} max {ch.CurrMax} A.");
        }
        #endregion
    }
}