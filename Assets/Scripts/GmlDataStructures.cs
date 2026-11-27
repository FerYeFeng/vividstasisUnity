using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace VividUnity
{
    public sealed partial class GmlRuntime
    {
        abstract class DataHandle { public double id; public bool destroyed; }
        sealed class DataMap : DataHandle
        {
            public readonly Dictionary<object, object> values = new Dictionary<object, object>();
            public readonly Dictionary<object, DataList> childLists = new Dictionary<object, DataList>();
        }
        sealed class DataList : DataHandle { public readonly List<object> values = new List<object>(); }
        sealed class DataQueue : DataHandle { public readonly Queue<object> values = new Queue<object>(); }
        sealed class DataPriority : DataHandle { public readonly List<(object value, double priority)> values = new List<(object, double)>(); }
        int nextDataHandle = 100000;
        readonly Dictionary<object, double> callableIds = new Dictionary<object, double>();
        readonly Dictionary<double, object> callableById = new Dictionary<double, object>();
        static readonly object undefinedMapKey = new object();
        static object MapKey(object key) => key ?? undefinedMapKey;
        double CallableId(object callable)
        {
            object key = callable is GmlFunction function ? (object)function.body : callable;
            if (!callableIds.TryGetValue(key, out double id)) {
                callableIds[key] = id = 100000 + callableIds.Count;
                callableById[id] = callable;
            }
            return id;
        }
        object Callable(object value) => value is double id && callableById.TryGetValue(id, out var callable) ? callable : value;
        T Data<T>(object value) where T : DataHandle
        {
            if (value is T handle && !handle.destroyed) return handle;
            throw new InvalidOperationException("Invalid original data structure: " + typeof(T).Name);
        }
        T NewData<T>() where T : DataHandle, new() => new T { id = nextDataHandle++ };
        static void ClearMap(DataMap map)
        {
            foreach (var list in map.childLists.Values)
                if (!list.destroyed) { list.values.Clear(); list.destroyed = true; }
            map.childLists.Clear();
            map.values.Clear();
        }
        static void ArraySet(List<object> values, int index, object value)
        {
            if (index < 0 || index > 10000) throw new ArgumentOutOfRangeException(nameof(index));
            while (values.Count <= index) values.Add(0d);
            values[index] = value;
        }
        public void DispatchAsync(string type)
        {
            var previous=Member(global,"async_load");
            var map=NewData<DataMap>(); map.values["type"]=type;
            global["async_load"]=map;
            try {
                foreach(var instance in instances.ToArray()) RunEvent(instance,"Other_70");
            }
            finally { global["async_load"]=previous; map.destroyed=true; }
        }
        void SetupDataStructureNatives()
        {
            Register("array_set", a => { ArraySet((List<object>)a[0], (int)Arg(a, 1), a[2]); return null; });
            Register("array_set_post", a => {
                var values = (List<object>)a[0]; int index = (int)Arg(a, 1);
                object previous = index >= 0 && index < values.Count ? values[index] : null;
                ArraySet(values, index, a[2]); return previous;
            });
            Register("array_copy", a => {
                var destination = (List<object>)a[0]; var source = (List<object>)a[2];
                int from = (int)Arg(a, 3), count = (int)Arg(a, 4), to = (int)Arg(a, 1);
                var copy = source.Skip(from).Take(count).ToArray();
                for (int i = 0; i < copy.Length; i++) ArraySet(destination, to + i, copy[i]);
                return null; });
            Register("array_concat", a => a.Cast<List<object>>().SelectMany(list => list).ToList());
            Register("array_shuffle_ext", a => {
                var values = (List<object>)a[0];
                for (int i = values.Count - 1; i > 0; i--) {
                    int other = random.Next(i + 1);
                    object value = values[i]; values[i] = values[other]; values[other] = value;
                }
                return null;
            });
            natives["array_sort"] = (env, a) => {
                var values = (List<object>)a[0];
                if (a[1] is GmlFunction || a[1] is GmlNative)
                    values.Sort((left, right) => Math.Sign(Number(Invoke(a[1], env.self, left, right))));
                else values.Sort((left, right) => (Truth(a[1]) ? 1 : -1) *
                    (left is string && right is string ? string.CompareOrdinal((string)left, (string)right) :
                        Number(left).CompareTo(Number(right))));
                return null;
            };
            Register("ds_map_create", a => NewData<DataMap>());
            Register("ds_map_set", a => {
                var map = Data<DataMap>(a[0]); var key = MapKey(a[1]);
                map.childLists.Remove(key); map.values[key] = a[2]; return null;
            });
            natives["ds_map_add"] = natives["ds_map_set"];
            natives["ds_map_replace"] = natives["ds_map_set"];
            Register("ds_map_add_list", a => {
                var map = Data<DataMap>(a[0]); var key = MapKey(a[1]); var list = Data<DataList>(a[2]);
                map.values[key] = list; map.childLists[key] = list; return null;
            });
            Register("ds_map_find_value", a => Data<DataMap>(a[0]).values.TryGetValue(MapKey(a[1]), out var value) ? value : null);
            Register("ds_map_exists", a => Data<DataMap>(a[0]).values.ContainsKey(MapKey(a[1])));
            Register("ds_map_empty", a => Data<DataMap>(a[0]).values.Count == 0);
            Register("ds_map_size", a => (double)Data<DataMap>(a[0]).values.Count);
            Register("ds_map_keys_to_array", a => {
                var keys = Data<DataMap>(a[0]).values.Keys.Select(key => key == undefinedMapKey ? null : key).ToArray();
                var result = a.Length > 1 ? (List<object>)a[1] : new List<object>();
                result.Clear(); result.AddRange(keys); return result;
            });
            Register("ds_map_clear", a => { ClearMap(Data<DataMap>(a[0])); return null; });
            Register("ds_map_delete", a => {
                var map = Data<DataMap>(a[0]); var key = MapKey(a[1]);
                map.childLists.Remove(key); return map.values.Remove(key);
            });
            Register("ds_map_find_first", a => Data<DataMap>(a[0]).values.Keys.FirstOrDefault());
            Register("ds_map_find_next", a => Data<DataMap>(a[0]).values.Keys.SkipWhile(key => !Equals(key, a[1])).Skip(1).FirstOrDefault());
            Register("ds_map_destroy", a => { var handle = Data<DataMap>(a[0]); ClearMap(handle); handle.destroyed = true; return null; });
            Register("ds_list_create", a => NewData<DataList>());
            Register("ds_list_add", a => { Data<DataList>(a[0]).values.AddRange(a.Skip(1)); return null; });
            Register("ds_list_size", a => (double)Data<DataList>(a[0]).values.Count);
            Register("ds_list_empty", a => Data<DataList>(a[0]).values.Count == 0);
            Register("ds_list_find_value", a => {
                var list = Data<DataList>(a[0]).values; int index = (int)Arg(a, 1);
                return index >= 0 && index < list.Count ? list[index] : null; });
            Register("ds_list_find_index", a => (double)Data<DataList>(a[0]).values.IndexOf(a[1]));
            Register("ds_list_set", a => { ArraySet(Data<DataList>(a[0]).values, (int)Arg(a, 1), a[2]); return null; });
            natives["ds_list_replace"] = natives["ds_list_set"];
            Register("ds_list_delete", a => { Data<DataList>(a[0]).values.RemoveAt((int)Arg(a, 1)); return null; });
            Register("ds_list_insert", a => { Data<DataList>(a[0]).values.Insert((int)Arg(a, 1), a[2]); return null; });
            Register("ds_list_clear", a => { Data<DataList>(a[0]).values.Clear(); return null; });
            Register("ds_list_destroy", a => { var handle = Data<DataList>(a[0]); handle.values.Clear(); handle.destroyed = true; return null; });
            Register("ds_queue_create", a => NewData<DataQueue>());
            Register("ds_queue_enqueue", a => { foreach (var value in a.Skip(1)) Data<DataQueue>(a[0]).values.Enqueue(value); return null; });
            Register("ds_queue_dequeue", a => {
                var queue = Data<DataQueue>(a[0]).values; return queue.Count > 0 ? queue.Dequeue() : null; });
            Register("ds_queue_head", a => {
                var queue = Data<DataQueue>(a[0]).values; return queue.Count > 0 ? queue.Peek() : null; });
            Register("ds_queue_size", a => (double)Data<DataQueue>(a[0]).values.Count);
            Register("ds_queue_empty", a => Data<DataQueue>(a[0]).values.Count == 0);
            Register("ds_queue_clear", a => { Data<DataQueue>(a[0]).values.Clear(); return null; });
            Register("ds_queue_destroy", a => { var handle = Data<DataQueue>(a[0]); handle.values.Clear(); handle.destroyed = true; return null; });
            Register("ds_priority_create", a => NewData<DataPriority>());
            Register("ds_priority_add", a => { Data<DataPriority>(a[0]).values.Add((a[1], Arg(a, 2))); return null; });
            Register("ds_priority_size", a => (double)Data<DataPriority>(a[0]).values.Count);
            Register("ds_priority_empty", a => Data<DataPriority>(a[0]).values.Count == 0);
            Register("ds_priority_find_min", a => Data<DataPriority>(a[0]).values.OrderBy(pair => pair.priority).Select(pair => pair.value).FirstOrDefault());
            Register("ds_priority_delete_min", a => {
                var values = Data<DataPriority>(a[0]).values;
                if (values.Count == 0) return null;
                int index = Enumerable.Range(0, values.Count).OrderBy(i => values[i].priority).First();
                var value = values[index].value; values.RemoveAt(index); return value; });
            Register("ds_priority_destroy", a => { var handle = Data<DataPriority>(a[0]); handle.values.Clear(); handle.destroyed = true; return null; });
            Register("is_real", a => a[0] is double || a[0] is float || a[0] is int || a[0] is DataHandle ||
                a[0] is GmlObject instance && instance.type != null);
            natives["is_numeric"] = natives["is_real"];
            Register("is_string", a => a[0] is string);
            Register("base64_encode", a => Convert.ToBase64String(Encoding.UTF8.GetBytes(TextArg(a, 0))));
            Register("base64_decode", a => {
                string encoded = TextArg(a, 0).TrimEnd('=');
                encoded = encoded.PadRight((encoded.Length + 3) / 4 * 4, '=');
                try { return Encoding.UTF8.GetString(Convert.FromBase64String(encoded)); }
                catch (FormatException) { return ""; }
            });
            Register("md5_string_utf8", a => {
                using (var digest = System.Security.Cryptography.MD5.Create())
                    return string.Concat(digest.ComputeHash(Encoding.UTF8.GetBytes(TextArg(a, 0)))
                        .Select(value => value.ToString("x2", System.Globalization.CultureInfo.InvariantCulture)));
            });
            Register("typeof", a => a[0] == null ? "undefined" : a[0] is string ? "string" : a[0] is bool ? "bool" :
                a[0] is List<object> ? "array" : a[0] is GmlFunction || a[0] is GmlNative ? "method" :
                a[0] is Dictionary<string, object> ? "struct" : "number");
            Register("string_byte_at", a => {
                var bytes = Encoding.UTF8.GetBytes(TextArg(a, 0)); int index = (int)Arg(a, 1) - 1;
                return index >= 0 && index < bytes.Length ? (double)bytes[index] : 0d; });
            Register("method_get_index", a => {
                return CallableId(a[0]); });
            Register("asset_get_index", a => globalFunctions.TryGetValue(TextArg(a, 0), out var callable) ?
                (object)CallableId(callable) : animationIds.TryGetValue(TextArg(a,0),out double curveId) ?
                (object)curveId : TextArg(a, 0));
            Register("string_replace", a => {
                string text = TextArg(a, 0), needle = TextArg(a, 1);
                int index = text.IndexOf(needle, StringComparison.Ordinal);
                return index < 0 || needle.Length == 0 ? text :
                    text.Substring(0, index) + TextArg(a, 2) + text.Substring(index + needle.Length); });
            Register("string_set_byte_at", a => {
                var bytes = Encoding.UTF8.GetBytes(TextArg(a, 0)); int index = (int)Arg(a, 1) - 1;
                if (index >= 0 && index < bytes.Length) bytes[index] = (byte)Arg(a, 2);
                return Encoding.UTF8.GetString(bytes); });
            Register("method_get_self", a => a[0] is GmlFunction function ? function.bound ?? function.closure.self : null);
            Register("animcurve_channel_new", a => new Dictionary<string, object> {
                { "type", 0d }, { "iterations", 16d }, { "points", new List<object>() } });
            Register("animcurve_point_new", a => new Dictionary<string, object> {
                { "posx", 0d }, { "posy", 0d }, { "th0", 0d }, { "th1", 0d }, { "tv0", 0d }, { "tv1", 0d } });
            SetupAnimationCurveNatives();
        }
    }
}
