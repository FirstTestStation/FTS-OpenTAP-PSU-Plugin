using OpenTap;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;

namespace FTS_PSU
{
    [Display("Basic PSU", Group: "FTS_PSU",
        Description: "Driver to communicate with a SCPI Power Supply. " +
                     "Supports single-output (E3644A) and multi-output (E3631A) models " +
                     "via XML-defined command sets.")]
    public class GenericPsu : ScpiInstrument
    {
        #region Private fields
        private bool _useOpcSync;
        #endregion

        #region Active state (shared with test steps)
        [Browsable(false)] public string  ActiveChannel { get; set; } = "";
        [Browsable(false)] public double  ActiveVoltage { get; set; } = 0.0;
        [Browsable(false)] public double  ActiveCurrent { get; set; } = 0.0;
        [Browsable(false)] public bool    OutputEnabled { get; set; } = false;
        #endregion

        #region Properties
        [Display("PSU Model", Group: "Setup", Order: 1,
            Description: "The exact model name (e.g. 'E3644A') used to look up command " +
                         "definitions in the XML repository.")]
        [AvailableValues(nameof(AvailableModelNames))]
        public string Model
        {
            get => _model;
            set { _model = value; OnPropertyChanged(nameof(Model)); }
        }
        private string _model;

        [Browsable(false)]
        public IEnumerable<string> AvailableModelNames => PsuScpiRepository.GetModels();

        [Display("Send Remote on Open", Group: "Connection", Order: 1.1,
            Description: "Puts the instrument into remote control state when the connection opens.")]
        public bool SendRemoteOnOpen { get; set; } = true;

        [Display("Send Local on Close", Group: "Connection", Order: 1.2,
            Description: "Returns the instrument to local (front panel) control when the connection closes.")]
        public bool SendLocalOnClose { get; set; } = true;
        #endregion

        #region Constructor
        public GenericPsu()
        {
            Name = "PSU";
            InitializeRepository();
        }
        #endregion

        #region Repository initialization
        private void InitializeRepository()
        {
            try
            {
                string pluginDir  = Path.GetDirectoryName(typeof(GenericPsu).Assembly.Location);
                string folderPath = Path.Combine(pluginDir ?? AppDomain.CurrentDomain.BaseDirectory, "PsuModels");

                if (!Directory.Exists(folderPath))
                {
                    Log.Warning($"PsuModels folder not found: {folderPath}. Creating directory.");
                    Directory.CreateDirectory(folderPath);
                    return;
                }

                PsuScpiRepository.Initialize(folderPath);
            }
            catch (Exception ex)
            {
                Log.Error("Failed to initialize PSU Repository: " + ex.Message);
            }
        }
        #endregion

        #region Open / Close
        public override void Open()
        {
            base.Open();

            var def = PsuScpiRepository.GetDefinition(Model)
                ?? throw new Exception($"Model '{Model}' not found in PsuModels folder.");

            _useOpcSync = def.CommSettings.UseOpcSync;

            if (SendRemoteOnOpen && !string.IsNullOrEmpty(def.CommonCommands.RemoteCommand))
            {
                Log.Info("Setting PSU to Remote mode.");
                ExecuteCommand(def.CommonCommands.RemoteCommand, expectQuery: false);
            }

            Log.Info($"[Open] PSU '{Model}' ready.");
        }

        public override void Close()
        {
            if (SendLocalOnClose)
            {
                var cmd = PsuScpiRepository.GetDefinition(Model)?.CommonCommands.LocalCommand;
                if (!string.IsNullOrEmpty(cmd))
                {
                    Log.Info("Setting PSU to Local mode.");
                    ExecuteCommand(cmd, expectQuery: false);
                }
            }
            base.Close();
        }
        #endregion

        #region Execution helpers

        /// <summary>Replaces {Channel} by the SCPI value of the channel. Templates without {Channel}, or a null channel, are returned unchanged.</summary>
        public static string ApplyChannel(string template, string channelScpi) =>
            string.IsNullOrEmpty(template) || channelScpi == null ? template : template.Replace("{Channel}", channelScpi);

        /// <summary>
        /// Selects a channel on multi-output models. No-op if ChannelSelectCommand is not defined.
        /// </summary>
        public void SelectChannel(string channelScpiValue)
        {
            var cc = PsuScpiRepository.GetDefinition(Model)?.CommonCommands;
            if (cc == null || string.IsNullOrEmpty(cc.ChannelSelectCommand)) return;
            if (string.IsNullOrEmpty(channelScpiValue)) return;

            string cmd = cc.ChannelSelectCommand.Replace("{Channel}", channelScpiValue);
            ExecuteCommand(cmd, expectQuery: false);
            ActiveChannel = channelScpiValue;
            Log.Info($"Channel selected: {channelScpiValue}");
        }

        /// <summary>
        /// Sends a command then queries back to validate the instrument accepted it.
        /// Uses tolerance from XML for numeric comparisons.
        /// </summary>
        public bool ScpiCommandValidated(string setCommand, string validateQuery, string expectedValue, string channel = null)
        {
            setCommand    = ApplyChannel(setCommand, channel);
            validateQuery = ApplyChannel(validateQuery, channel);

            if (string.IsNullOrEmpty(setCommand)) return true;

            ExecuteCommand(setCommand, expectQuery: false);

            if (string.IsNullOrEmpty(validateQuery)) return true;

            TapThread.Sleep(200);
            string actual = ExecuteCommand(validateQuery, expectQuery: true);

            double tolerance = PsuScpiRepository.GetDefinition(Model)
                                   ?.CommonCommands.ValidationTolerance ?? 0.01;

            bool match = ScpiHelper.ValuesMatch(expectedValue, actual, tolerance);
            if (!match)
                Log.Error("Validation Failed — Cmd: {0} | Expected: {1} | Got: {2}",
                          setCommand, expectedValue, actual);
            else
                Log.Info("Validation Passed for {0}", setCommand);

            return match;
        }

        public string ExecuteCommand(string command, bool expectQuery = false, string channel = null)
        {
            command = ApplyChannel(command, channel);
            string response = null;

            if (expectQuery)
            {
                response = ScpiQuery(command).Trim();
            }
            else
            {
                if (_useOpcSync)
                {
                    string opcResponse = ScpiQuery($"{command};*OPC?").Trim();
                    if (opcResponse != "1")
                        Log.Warning("OPC Sync failed for command '{0}'. Received: '{1}'", command, opcResponse);
                }
                else
                {
                    ScpiCommand(command, false);
                }
            }

            return response;
        }

        public void WaitForIdle()
        {
            try
            {
                string result = ExecuteCommand("*OPC?", expectQuery: true);
                if (result?.Trim() != "1")
                    Log.Warning("PSU did not return '1' for *OPC? — status uncertain.");
            }
            catch (Exception ex)
            {
                Log.Error($"WaitForIdle failed: {ex.Message}");
            }
        }
        #endregion
    }
}
