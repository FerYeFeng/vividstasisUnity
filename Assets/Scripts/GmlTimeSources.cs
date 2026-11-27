using System;
using System.Collections.Generic;
using System.Linq;

namespace VividUnity
{
    public sealed partial class GmlRuntime
    {
        sealed class TimeSource
        {
            public GmlObject owner;
            public object callback;
            public object[] arguments;
            public double period, remaining;
            public int repetitions;
            public bool seconds, running, destroyed, disposable;
        }
        readonly List<TimeSource> timeSources = new List<TimeSource>();

        void SetupTimeSourceNatives()
        {
            natives["time_source_create"] = (env, args) =>
            {
                string parent = TextArg(args, 0);
                if (parent != "time_source_game" && parent != "time_source_global")
                    throw new NotSupportedException("Unsupported original timer parent: " + parent);
                var source = CreateTimeSource(env.self, args[3], args[4] as List<object>,
                    Arg(args, 1), TextArg(args, 2), (int)Arg(args, 5, 1));
                return source;
            };
            Register("time_source_start", args => {
                if (args[0] is TimeSource source && !source.destroyed) source.running = true;
                return null; });
            Register("time_source_stop", args => {
                if (args[0] is TimeSource source) {
                    source.running = false; source.remaining = source.period;
                }
                return null; });
            Register("time_source_pause", args => {
                if (args[0] is TimeSource source) source.running = false;
                return null; });
            natives["time_source_resume"] = natives["time_source_start"];
            Register("time_source_destroy", args => {
                if (args[0] is TimeSource source) source.destroyed = true;
                return null; });
            natives["call_later"] = (env, args) =>
            {
                var source = CreateTimeSource(env.self, args[2], null, Arg(args, 0),
                    TextArg(args, 1), Truth(args.Length > 3 ? args[3] : false) ? -1 : 1);
                source.running = true;
                source.disposable = true;
                return source;
            };
        }
        TimeSource CreateTimeSource(GmlObject owner, object callback, List<object> arguments,
            double period, string units, int repetitions)
        {
            if (units != "time_source_units_seconds" && units != "time_source_units_frames")
                throw new NotSupportedException("Unsupported original timer unit: " + units);
            var source = new TimeSource { owner = owner, callback = callback,
                arguments = arguments?.ToArray() ?? Array.Empty<object>(), period = Math.Max(0, period),
                remaining = Math.Max(0, period), seconds = units == "time_source_units_seconds",
                repetitions = repetitions };
            timeSources.Add(source);
            return source;
        }
        void StepTimeSources(double elapsed)
        {
            foreach (var source in timeSources.ToArray())
            {
                if (source.owner != null && source.owner.destroyed) source.destroyed = true;
                if (source.destroyed || !source.running || source.repetitions == 0) continue;
                double advance = source.seconds ? Math.Max(0, elapsed) : 1;
                source.remaining -= advance;
                if (source.remaining > 1e-9) continue;
                // A callback may destroy its own timer or create another one.
                source.remaining = source.period <= 0 ? 0 :
                    source.period + source.remaining % source.period;
                if (source.repetitions > 0 && --source.repetitions == 0) source.running = false;
                Invoke(source.callback, source.owner, source.arguments);
                if (source.disposable && source.repetitions == 0) source.destroyed = true;
            }
            timeSources.RemoveAll(source => source.destroyed);
        }
        void StepAlarms(IEnumerable<GmlObject> frameInstances)
        {
            foreach (var instance in frameInstances)
            {
                if (instance.destroyed || instance.inactive || !(Member(instance, "alarm") is List<object> alarms)) continue;
                for (int index = 0; index < Math.Min(12, alarms.Count) && !instance.destroyed; index++)
                {
                    double value = Number(alarms[index]);
                    if (value < 0) continue;
                    value -= 1;
                    alarms[index] = value;
                    if (value == 0) RunEvent(instance, "Alarm_" + index);
                }
            }
        }
    }
}
