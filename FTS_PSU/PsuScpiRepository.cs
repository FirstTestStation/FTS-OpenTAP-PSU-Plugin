using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml.Linq;

namespace FTS_PSU
{
    public static class PsuScpiRepository
    {
        private static readonly Dictionary<string, PsuDefinition> _cache =
            new Dictionary<string, PsuDefinition>(StringComparer.OrdinalIgnoreCase);

        // ── Initialize from folder ────────────────────────────────────────────
        public static void Initialize(string folderPath)
        {
            if (!Directory.Exists(folderPath)) return;
            _cache.Clear();

            foreach (var file in Directory.GetFiles(folderPath, "*.xml"))
            {
                try
                {
                    foreach (var node in XDocument.Load(file).Descendants("Psu"))
                    {
                        var def = ParsePsuNode(node);
                        if (def != null && !string.IsNullOrEmpty(def.Model))
                            _cache[def.Model] = def;
                    }
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"[PsuRepo] Failed to load {file}: {ex.Message}");
                }
            }
        }

        public static IEnumerable<string> GetModels() => _cache.Keys.OrderBy(k => k);

        public static PsuDefinition GetDefinition(string model) =>
            !string.IsNullOrEmpty(model) && _cache.TryGetValue(model, out var def) ? def : null;

        public static IEnumerable<PsuChannel> GetChannels(string model) =>
            GetDefinition(model)?.Channels ?? Enumerable.Empty<PsuChannel>();

        public static IEnumerable<PsuRange> GetVoltageRanges(string model) =>
    GetDefinition(model)?.CommonCommands?.VoltageRanges ?? Enumerable.Empty<PsuRange>();

        public static PsuRange GetVoltageRange(string model, string rangeName) =>
            GetVoltageRanges(model)
                .FirstOrDefault(r =>
                    string.Equals(r.Name, rangeName, StringComparison.OrdinalIgnoreCase));



        // ── Alias lookups ──────────────────────────────────────────────────────
        // Alias = standard name stored in the TapPlan. Falls back to Name when the attribute is absent.
        // The test steps SHOW the labels of the PSU currently assigned, but only the Alias is stored.
        // Lookups accept an Alias first, then (for old TapPlans) the instrument Name.
        private static string AliasOf(XElement e) =>
            e.Attribute("Alias")?.Value ?? e.Attribute("Name")?.Value;

        public static PsuChannel FindChannel(PsuDefinition def, string key)
        {
            if (def == null || string.IsNullOrEmpty(key)) return null;
            return def.Channels.FirstOrDefault(c => c.Alias == key) ?? def.Channels.FirstOrDefault(c => c.Name == key);
        }

        public static PsuRange FindRange(string model, string key)
        {
            if (string.IsNullOrEmpty(key)) return null;
            var ranges = GetVoltageRanges(model).ToList();
            return ranges.FirstOrDefault(r => string.Equals(r.Alias, key, StringComparison.OrdinalIgnoreCase))
                ?? ranges.FirstOrDefault(r => string.Equals(r.Name, key, StringComparison.OrdinalIgnoreCase));
        }

        // "SCPI — Description" was the stored format before aliases existed: keep old TapPlans readable.
        private static string StripLegacy(string key) =>
            key != null && key.Contains(" — ")
                ? key.Split(new[] { " — " }, StringSplitOptions.None)[0].Trim()
                : key?.Trim();

        public static PsuXmlItem FindCommand(PsuDefinition def, string key)
        {
            key = StripLegacy(key);
            if (def == null || string.IsNullOrEmpty(key)) return null;
            return def.Commands.FirstOrDefault(c => c.Alias == key)
                ?? def.Commands.FirstOrDefault(c => c.Name == key)
                ?? def.Commands.FirstOrDefault(c => c.ScpiValue == key);
        }

        public static PsuParamCmd FindParamCommand(PsuDefinition def, string key)
        {
            key = StripLegacy(key);
            if (def == null || string.IsNullOrEmpty(key)) return null;
            return def.CommandsWithParam.FirstOrDefault(c => c.Alias == key)
                ?? def.CommandsWithParam.FirstOrDefault(c => c.Name == key);
        }

        public static PsuXmlItem FindQuery(PsuDefinition def, string key)
        {
            key = StripLegacy(key);
            if (def == null || string.IsNullOrEmpty(key)) return null;
            return def.Queries.FirstOrDefault(q => q.Alias == key)
                ?? def.Queries.FirstOrDefault(q => q.Name == key)
                ?? def.Queries.FirstOrDefault(q => q.ScpiValue == key);
        }

        // Labels shown in the editor for commands / queries
        public static string CommandLabel(PsuXmlItem c) => $"{c.ScpiValue} — {c.Description}";
        public static string ParamCommandLabel(PsuParamCmd c) => $"{c.Name} — {c.Description}";
        public static string QueryLabel(PsuXmlItem q) => $"{q.ScpiValue} — {q.Description}";

        /// <summary>Label picked in the editor -> alias to store. Unknown text is kept as is (treated as an alias).</summary>
        public static string ToAlias<T>(IEnumerable<T> items, Func<T, string> label, Func<T, string> alias, string value)
            where T : class
        {
            if (string.IsNullOrEmpty(value)) return "";
            var item = items?.FirstOrDefault(i => label(i) == value);
            return item != null ? alias(item) : value;
        }

        // ── XML parser ────────────────────────────────────────────────────────




        private static PsuDefinition ParsePsuNode(XElement node)
        {
            var def = new PsuDefinition { Model = node.Attribute("Model")?.Value };

            // Communication settings
            var comm = node.Element("CommunicationSettings");
            if (comm != null)
            {
                def.CommSettings.UseOpcSync = bool.TryParse(
                    comm.Element("UseOpcSync")?.Value, out bool opc) && opc;
                def.CommSettings.SuccessPrompt        = comm.Element("SuccessPrompt")?.Value;
                def.CommSettings.CommandErrorPrompt   = comm.Element("CommandErrorPrompt")?.Value;
                def.CommSettings.ExecutionErrorPrompt = comm.Element("ExecutionErrorPrompt")?.Value;
            }

            // Common commands
            var cc = node.Element("CommonCommands");
            if (cc != null)
            {
                var c = def.CommonCommands;

                c.RemoteCommand = cc.Element("RemoteCommand")?.Value;
                c.LocalCommand  = cc.Element("LocalCommand")?.Value;

                c.OutputOnCommand  = cc.Element("OutputOnCommand")?.Value;
                c.OutputOffCommand = cc.Element("OutputOffCommand")?.Value;
                c.OutputQuery      = cc.Element("OutputQuery")?.Value;
                c.OutputOn         = cc.Element("OutputOn")?.Value;
                c.OutputOff        = cc.Element("OutputOff")?.Value;

                c.ChannelSelectCommand = cc.Element("ChannelSelectCommand")?.Value;
                c.ChannelSelectQuery   = cc.Element("ChannelSelectQuery")?.Value;

                c.VoltageCommand = cc.Element("VoltageCommand")?.Value;
                c.VoltageQuery   = cc.Element("VoltageQuery")?.Value;
                c.CurrentCommand = cc.Element("CurrentCommand")?.Value;
                c.CurrentQuery   = cc.Element("CurrentQuery")?.Value;

                c.MeasVoltageQuery = cc.Element("MeasVoltageQuery")?.Value;
                c.MeasCurrentQuery = cc.Element("MeasCurrentQuery")?.Value;

                c.OvpLevelCommand = cc.Element("OvpLevelCommand")?.Value;
                c.OvpLevelQuery   = cc.Element("OvpLevelQuery")?.Value;
                c.OvpStateOnCmd   = cc.Element("OvpStateOnCmd")?.Value;
                c.OvpStateOffCmd  = cc.Element("OvpStateOffCmd")?.Value;
                c.OvpStateQuery   = cc.Element("OvpStateQuery")?.Value;
                c.OcpStateOnCmd   = cc.Element("OcpStateOnCmd")?.Value;
                c.OcpStateOffCmd  = cc.Element("OcpStateOffCmd")?.Value;
                c.OcpStateQuery   = cc.Element("OcpStateQuery")?.Value;
                c.OcpLevelCommand = cc.Element("OcpLevelCommand")?.Value;
                c.OcpLevelQuery   = cc.Element("OcpLevelQuery")?.Value;

                c.VoltageRangeCommand = cc.Element("VoltageRangeCommand")?.Value;
                c.VoltageRangeQuery = cc.Element("VoltageRangeQuery")?.Value;

                c.TrackingCommand = cc.Element("TrackingCommand")?.Value;
                c.TrackingQuery   = cc.Element("TrackingQuery")?.Value;

                c.SystemErrorQuery = cc.Element("SystemErrorQuery")?.Value;

                if (double.TryParse(cc.Element("ValidationTolerance")?.Value,
                    System.Globalization.NumberStyles.Any,
                    System.Globalization.CultureInfo.InvariantCulture, out double tol))
                    c.ValidationTolerance = tol;
            }

            // Channels
            foreach (var ch in node.Descendants("Channel"))
            {
                var channel = new PsuChannel
                {
                    Name        = ch.Attribute("Name")?.Value,
                    Alias = AliasOf(ch),
                    ScpiValue   = ch.Attribute("ScpiValue")?.Value,
                    Description = ch.Attribute("Description")?.Value ?? "",
                };
                if (double.TryParse(ch.Attribute("VoltMin")?.Value,
                    System.Globalization.NumberStyles.Any,
                    System.Globalization.CultureInfo.InvariantCulture, out double vmin)) channel.VoltMin = vmin;
                if (double.TryParse(ch.Attribute("VoltMax")?.Value,
                    System.Globalization.NumberStyles.Any,
                    System.Globalization.CultureInfo.InvariantCulture, out double vmax)) channel.VoltMax = vmax;
                if (double.TryParse(ch.Attribute("CurrMin")?.Value,
                    System.Globalization.NumberStyles.Any,
                    System.Globalization.CultureInfo.InvariantCulture, out double imin)) channel.CurrMin = imin;
                if (double.TryParse(ch.Attribute("CurrMax")?.Value,
                    System.Globalization.NumberStyles.Any,
                    System.Globalization.CultureInfo.InvariantCulture, out double imax)) channel.CurrMax = imax;
                if (!string.IsNullOrEmpty(channel.Name))
                    def.Channels.Add(channel);
            }

            def.CommonCommands.VoltageRanges = node.Element("VoltageRanges")
    ?.Elements("PsuRange")
    .Select(r => new PsuRange
    {
        Name = r.Attribute("Name")?.Value,
        Alias = AliasOf(r),
        ScpiValue = r.Attribute("ScpiValue")?.Value,
        VoltMax = double.TryParse(r.Attribute("VoltMax")?.Value,
                        System.Globalization.NumberStyles.Any,
                        System.Globalization.CultureInfo.InvariantCulture,
                        out var v) ? v : 0.0
    }).ToList() ?? new List<PsuRange>();


            // Predefined fixed commands
            foreach (var cmd in node.Element("Commands")?.Elements("Command")
                      ?? Enumerable.Empty<XElement>())
            {
                def.Commands.Add(new PsuXmlItem
                {
                    Name = cmd.Attribute("Name")?.Value,
                    Alias = AliasOf(cmd),
                    ScpiValue = cmd.Attribute("Scpi")?.Value,
                    Description = cmd.Attribute("Description")?.Value ?? ""
                });
            }

            // ── Parameterized commands ────────────────────────────────────────────────
            foreach (var cmd in node.Element("ParamCommands")?.Elements("ParamCommand")
                                ?? Enumerable.Empty<XElement>())
            {
                def.CommandsWithParam.Add(new PsuParamCmd
                {
                    Name = cmd.Attribute("Name")?.Value,
                    Alias = AliasOf(cmd),
                    Scpi = cmd.Attribute("Scpi")?.Value,
                    Description = cmd.Attribute("Description")?.Value ?? "",
                    ParamLabel = cmd.Attribute("ParamLabel")?.Value ?? "Value",
                    ParamLabel2 = cmd.Attribute("ParamLabel2")?.Value ?? ""
                });
            }

            // ── Queries ───────────────────────────────────────────────────────────────
            foreach (var qry in node.Element("Queries")?.Elements("Query")
                                ?? Enumerable.Empty<XElement>())
            {
                def.Queries.Add(new PsuXmlItem
                {
                    Name = qry.Attribute("Name")?.Value,
                    Alias = AliasOf(qry),
                    ScpiValue = qry.Attribute("Scpi")?.Value,
                    Description = qry.Attribute("Description")?.Value ?? ""
                });
            }


            return def;
        }
    }
}
