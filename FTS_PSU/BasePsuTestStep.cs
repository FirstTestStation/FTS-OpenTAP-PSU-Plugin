using OpenTap;
using System.Collections.Generic;
using System.Linq;
using System;

namespace FTS_PSU
{
    public abstract class BasePsuTestStep : TestStep
    {
        private string GetMeta(string key)
        {
            var p = PlanRun?.Parameters.FirstOrDefault(x => x.Name == key);
            return p?.Value?.ToString() ?? "";
        }

        private void PublishResult(string param, IConvertible value, IConvertible low,
                                   IConvertible high, string unit, Verdict verdict)
        {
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
    }
}
