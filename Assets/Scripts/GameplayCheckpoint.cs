using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;

namespace VividUnity
{
    // Restore the existing object graph so bound GML functions and native
    // closures still refer to the same instances after a short rewind.
    public sealed class GameplayCheckpoint
    {
        sealed class Identity : IEqualityComparer<object>
        {
            public new bool Equals(object a, object b) => ReferenceEquals(a,b);
            public int GetHashCode(object value) => RuntimeHelpers.GetHashCode(value);
        }
        sealed class State
        {
            public object owner;
            public FieldInfo[] fields;
            public object[] values, keys;
            public Array array;
            public string[] strings;
            public void Restore()
            {
                if(fields!=null) {
                    for(int i=0;i<fields.Length;i++)
                        if(!fields[i].IsInitOnly) fields[i].SetValue(owner,values[i]);
                    return;
                }
                if(array!=null) Array.Copy(array,(Array)owner,array.Length);
                else if(owner is IDictionary dictionary) {
                    dictionary.Clear();
                    for(int i=0;i<keys.Length;i++) dictionary.Add(keys[i],values[i]);
                }
                else if(owner is IList list) {
                    list.Clear();
                    foreach(var value in values) list.Add(value);
                }
                else if(owner is HashSet<string> set) {
                    set.Clear();
                    foreach(var value in strings) set.Add(value);
                }
                else if(owner is Queue<object> queue) {
                    queue.Clear();
                    foreach(var value in values) queue.Enqueue(value);
                }
                else if(owner is Queue<string> lines) {
                    lines.Clear();
                    foreach(var value in strings) lines.Enqueue(value);
                }
            }
        }
        static readonly Dictionary<Type,FieldInfo[]> fieldCache=new Dictionary<Type,FieldInfo[]>();
        readonly HashSet<object> visited=new HashSet<object>(new Identity());
        readonly List<State> states=new List<State>();
        public readonly GmlRuntime Runtime;
        public readonly PlaySession Session;
        public readonly double Time, Rate;
        public readonly float Volume;
        public int ObjectCount => states.Count;

        public GameplayCheckpoint(EffectDirector director,PlaySession session,double rate,float volume)
            : this(director.runtime,session,rate,volume)
        {
            CaptureFields(director,new[] {"previousTime","judgeAlpha","earlyAlpha","comboAge","judgeAge",
                "lastJudge","judgeColor","skinHits","skinPress"});
        }
        public GameplayCheckpoint(GmlRuntime runtime,PlaySession session,double rate,float volume)
        {
            Runtime=runtime; Session=session; Time=runtime.TimeSeconds; Rate=rate; Volume=volume;
            // Chart note data and parsed code are immutable during gameplay.
            // Excluding these shared tables keeps capture independent of chart length.
            runtime.VisitChartData(value=>visited.Add(value));
            Visit(runtime);
            Visit(session);
        }
        public void Restore()
        {
            foreach(var state in states) state.Restore();
        }
        static FieldInfo[] Fields(Type type)
        {
            if(!fieldCache.TryGetValue(type,out var fields)) {
                fields=type.GetFields(BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic);
                fieldCache[type]=fields;
            }
            return fields;
        }
        void CaptureFields(object owner,string[] names=null)
        {
            var fields=Fields(owner.GetType());
            if(names!=null) {
                var selected=new List<FieldInfo>();
                foreach(var field in fields)
                    if(Array.IndexOf(names,field.Name)>=0) selected.Add(field);
                fields=selected.ToArray();
            }
            var values=new object[fields.Length];
            for(int i=0;i<fields.Length;i++) values[i]=fields[i].GetValue(owner);
            states.Add(new State {owner=owner,fields=fields,values=values});
            for(int i=0;i<fields.Length;i++) {
                if(owner is GmlRuntime && (fields[i].Name=="definitions" || fields[i].Name=="natives" ||
                    fields[i].Name=="program" || fields[i].Name=="eventBindings")) continue;
                Visit(values[i]);
            }
        }
        static bool RuntimeType(Type type)
        {
            for(var current=type;current!=null;current=current.DeclaringType)
                if(current==typeof(GmlRuntime) ||
                    current==typeof(EffectDirector) && type!=typeof(EffectDirector)) return true;
            return type==typeof(GmlObject) || type==typeof(GmlFunction) || type==typeof(GmlEnvironment) ||
                type==typeof(GmlDraw) || type==typeof(PlaySession) || type==typeof(OsuSkinPress) ||
                type.FullName.StartsWith("System.Random",StringComparison.Ordinal);
        }
        void Visit(object value)
        {
            if(value is ValueTuple<object,double> priority) {Visit(priority.Item1);return;}
            if(value==null || value is string || value.GetType().IsValueType || !visited.Add(value)) return;
            if(value is Delegate callback) {
                if(callback.Target!=null && RuntimeType(callback.Target.GetType())) Visit(callback.Target);
                return;
            }
            if(value is Array array) {
                states.Add(new State {owner=array,array=(Array)array.Clone()});
                if(!array.GetType().GetElementType().IsValueType)
                    foreach(var item in array) Visit(item);
                return;
            }
            if(value is IDictionary dictionary) {
                var keys=new object[dictionary.Count];
                var values=new object[dictionary.Count];
                int index=0;
                foreach(DictionaryEntry entry in dictionary) {
                    keys[index]=entry.Key; values[index++]=entry.Value;
                    Visit(entry.Key); Visit(entry.Value);
                }
                states.Add(new State {owner=value,keys=keys,values=values});
                if(value is GmlObject) CaptureFields(value,new[] {"type","destroyed","inactive"});
                return;
            }
            if(value is IList list && !list.IsReadOnly) {
                var values=new object[list.Count];
                list.CopyTo(values,0);
                states.Add(new State {owner=value,values=values});
                foreach(var item in values) Visit(item);
                return;
            }
            if(value is HashSet<string> set) {
                var strings=new string[set.Count];set.CopyTo(strings);
                states.Add(new State {owner=value,strings=strings});
                return;
            }
            if(value is Queue<object> queue) {
                var values=queue.ToArray();
                states.Add(new State {owner=value,values=values});
                foreach(var item in values) Visit(item);
                return;
            }
            if(value is Queue<string> lines) {
                states.Add(new State {owner=value,strings=lines.ToArray()});
                return;
            }
            if(RuntimeType(value.GetType())) CaptureFields(value);
        }
    }
}
