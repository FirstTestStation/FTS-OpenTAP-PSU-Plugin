using OpenTap;
using System;
using System.ComponentModel;
using System.Globalization;

namespace FTS_PSU
{
    [Display("PSU Measure", Groups: new[] { "FTS_PSU" },
        Description: "Reads back the actual output voltage and/or current from the PSU " +
                     "and validates against Low/High limits. Results are published.")]
    public class PsuMeasure : BasePsuTestStep
    {
        public enum MeasureTarget { Voltage, Current }

        #region PSU + cache
        private GenericPsu _psu;

        [Display("PSU", Group: "Hardware", Order: 1)]
        public override GenericPsu Psu
        {
            get => _psu;
            set
            {
                _psu = value;
                _cc  = null;
                OnPropertyChanged(nameof(AvailableChannels));
                OnPropertyChanged(nameof(IsMultiChannel));
                OnPropertyChanged(nameof(IsVoltageSupported));
                OnPropertyChanged(nameof(IsCurrentSupported));
            }
        }

        private PsuCommonCommands _cc;
        private PsuCommonCommands CC =>
            _cc ??= PsuScpiRepository.GetDefinition(_psu?.Model)?.CommonCommands;
        #endregion

        #region Visibility helpers
        [Browsable(false)]
        public bool IsVoltageSupported => !string.IsNullOrEmpty(CC?.MeasVoltageQuery);

        [Browsable(false)]
        public bool IsCurrentSupported => !string.IsNullOrEmpty(CC?.MeasCurrentQuery);
        #endregion

        #region Properties

        // The Channel property (ChannelName / ChannelAlias) comes from BasePsuTestStep

        [Display("Measure", Group: "Setup", Order: 3,
            Description: "Select which parameter to read back from the instrument.")]
        public MeasureTarget Target { get; set; } = MeasureTarget.Voltage;

        [Display("Low Limit", Group: "Limits", Order: 10,
            Description: "Minimum acceptable value. Verdict is Fail if reading is below this.")]
        public double LowLimit { get; set; } = 0.0;

        [Display("High Limit", Group: "Limits", Order: 11,
            Description: "Maximum acceptable value. Verdict is Fail if reading is above this.")]
        public double HighLimit { get; set; } = 6.0;

        [Output]
        [Display("Measured Value", Group: "Output", Order: 20,
            Description: "Numeric value returned by the instrument.")]
        public double MeasuredValue { get; private set; }

        [Output]
        [Display("Measured Unit", Group: "Output", Order: 21)]
        public string MeasuredUnit { get; private set; } = "";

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

            string query;
            string unit;

            switch (Target)
            {
                case MeasureTarget.Voltage:
                    query = cc.MeasVoltageQuery;
                    unit  = "V";
                    break;
                case MeasureTarget.Current:
                    query = cc.MeasCurrentQuery;
                    unit  = "A";
                    break;
                default:
                    throw new InvalidOperationException($"Unknown target: {Target}");
            }

            if (string.IsNullOrEmpty(query))
            {
                Log.Warning($"Measure query for {Target} not defined in XML for model '{Psu.Model}'.");
                UpgradeVerdict(Verdict.Inconclusive);
                return;
            }

            string raw = Exec(query, expectQuery: true) ?? "";

            if (!double.TryParse(raw, NumberStyles.Any, CultureInfo.InvariantCulture, out double value))
            {
                Log.Error($"Could not parse '{raw}' as a number for {Target} measurement.");
                UpgradeVerdict(Verdict.Fail);
                return;
            }

            MeasuredValue = value;
            MeasuredUnit  = unit;

            bool pass = value >= LowLimit && value <= HighLimit;
            Verdict verdict = pass ? Verdict.Pass : Verdict.Fail;

            PublishDouble(Target.ToString(), value, LowLimit, HighLimit, unit, verdict);
            UpgradeVerdict(verdict);
        }
        #endregion
    }
}
