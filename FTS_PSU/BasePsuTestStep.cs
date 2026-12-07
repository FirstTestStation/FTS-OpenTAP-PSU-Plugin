using OpenTap;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Xml.Serialization;
using System;

namespace FTS_PSU
{
    public abstract class BasePsuTestStep : TestStep
    {
        #region Instrument + channel

        /// <summary>The PSU used by the step (each step declares it with its own display attributes).</summary>
        public abstract GenericPsu Psu { get; set; }

        protected const string DefaultChannelLabel = "(default)";

        protected PsuDefinition GetDef() => PsuScpiRepository.GetDefinition(Psu?.Model);

        // Stored in the TapPlan: PSU-independent alias of the channel ("" = default, no channel selection)
        [Browsable(false)]
        public string ChannelAlias { get; set; } = "";

        [Browsable(false)]
        public bool IsMultiChannel => PsuScpiRepository.GetChannels(Psu?.Model).Count() > 1;

        [Browsable(false)]
        public IEnumerable<string> AvailableChannels =>
            PsuScpiRepository.GetChannels(Psu?.Model).Select(c => c.Name).Prepend(DefaultChannelLabel);

        // Shown in the editor: the channel name of the selected PSU (not saved in the TapPlan)
        [Display("Channel", Group: "Setup", Order: 2,
            Description: "Output channel. Replaces {Channel} in the SCPI of the XML and selects the channel " +
                         "when the model defines a channel select command. Shown only for multi-channel PSUs.")]
        [EnabledIf(nameof(IsMultiChannel), true, HideIfDisabled = true)]
        [AvailableValues(nameof(AvailableChannels))]
        [Browsable(true)] // XmlIgnore hides a setting from the editor unless Browsable(true) is explicit
        [XmlIgnore]
        public string ChannelName
        {
            get => string.IsNullOrEmpty(ChannelAlias)
                ? DefaultChannelLabel
                : PsuScpiRepository.FindChannel(GetDef(), ChannelAlias)?.Name ?? ChannelAlias;
            set => ChannelAlias = value == DefaultChannelLabel
                ? ""
                : PsuScpiRepository.ToAlias(GetDef()?.Channels, c => c.Name, c => c.Alias, value);
        }

        protected PsuChannel SelectedChannel => PsuScpiRepository.FindChannel(GetDef(), ChannelAlias);

        /// <summary>SCPI value of the selected channel (null = default channel).</summary>
        protected string ChannelScpi => SelectedChannel?.ScpiValue;

        /// <summary>Fails the step when the channel alias does not exist on the PSU (e.g. TapPlan moved to another model).</summary>
        protected bool CheckChannel()
        {
            if (string.IsNullOrEmpty(ChannelAlias) || Psu == null) return true;
            if (SelectedChannel != null) return true;
            Log.Error($"Channel '{ChannelAlias}' is not available on {Psu.Model}.");
            UpgradeVerdict(Verdict.Fail);
            return false;
        }

        /// <summary>Selects the channel on the instrument (no-op for the default channel, single-channel models
        /// and models without a channel select command).</summary>
        protected void PrepareChannel()
        {
            var ch = SelectedChannel;
            if (ch != null && IsMultiChannel) Psu.SelectChannel(ch.ScpiValue);
        }

        private void WarnIfChannelMissing(string template)
        {
            if (ChannelScpi == null && template != null && template.Contains("{Channel}"))
                Log.Warning($"'{template}' contains {{Channel}} but no channel is selected in the step.");
        }

        // SCPI wrappers: {Channel} is replaced by the channel of the step
        protected bool Validated(string setCommand, string validateQuery, string expectedValue)
        {
            WarnIfChannelMissing(setCommand);

            bool ok = Psu.ScpiCommandValidated(setCommand, validateQuery, expectedValue, ChannelScpi);

            // Escalate the step verdict on any validation failure
            if (!ok)
                UpgradeVerdict(Verdict.Fail);

            return ok;
        }

        protected string Exec(string command, bool expectQuery = false)
        {
            WarnIfChannelMissing(command);
            return Psu.ExecuteCommand(command, expectQuery, ChannelScpi);
        }

        protected string WithChannel(string template) => GenericPsu.ApplyChannel(template, ChannelScpi);

        #endregion

        #region Results

        private string GetMeta(string key)
        {
            var p = PlanRun?.Parameters.FirstOrDefault(x => x.Name == key);
            return p?.Value?.ToString() ?? "";
        }

        private void PublishResult(string param, IConvertible value, IConvertible low,
                                   IConvertible high, string unit, Verdict verdict)
        {
            // Default channel keeps the plain parameter name (results identical on every PSU);
            // an explicit channel is suffixed, for example "Voltage CH2"
            if (IsMultiChannel && !string.IsNullOrEmpty(ChannelAlias)) param = $"{param} {ChannelAlias}";

            var columns = new List<string>();
            var values  = new List<IConvertible>();

            AddMeta("SerialNumber",  columns, values);
            AddMeta("ProductName",   columns, values);
            AddMeta("ProductNumber", columns, values);
            AddMeta("FixtureName",   columns, values);
            AddMeta("FixtureNumber", columns, values);
            AddMeta("FixtureSerial", columns, values);
            AddMeta("ID",            columns, values);

            columns.AddRange(new[] { "StepName", "Parameter", "Value",
                                     "LowerLimit", "UpperLimit", "Units", "Status" });
            values.AddRange(new IConvertible[]
                { Name, param, value, low, high, unit ?? "", verdict.ToString() });

            Results.Publish("TestResults", columns, values.ToArray());
        }

        private void AddMeta(string key, List<string> columns, List<IConvertible> values)
        {
            string v = GetMeta(key);
            if (string.IsNullOrEmpty(v)) return;
            columns.Add(key);
            values.Add(v);
        }

        protected void PublishDouble(string param, double value, double low, double high,
                                     string unit, Verdict verdict)
        {
            Log.Info($"[{Name}] {param} = {value} ({unit}) | Limits [{low}, {high}] | {verdict}");
            PublishResult(param, value, low, high, unit, verdict);
        }

        protected void PublishString(string param, string actual, string expected,
                                     string unit, Verdict verdict)
        {
            Log.Info($"[{Name}] {param} = '{actual}' | Expected '{expected}' | {verdict}");
            PublishResult(param, actual, expected, expected, unit, verdict);
        }

        #endregion
    }
}
