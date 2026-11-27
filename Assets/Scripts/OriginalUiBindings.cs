using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEngine;

namespace VividUnity
{
    public static class OriginalUiBindings
    {
        [Serializable] sealed class Layout { public Binding[] bindings; }
        [Serializable] sealed class Binding { public string field; public string[] names; }

        // Restore references to authored objects, including inactive panels.
        public static void Restore(MonoBehaviour owner, string folder, GameObject view)
        {
            var layout = JsonUtility.FromJson<Layout>(File.ReadAllText(
                Path.Combine(ContentFiles.Root, folder, "layout.json")));
            var local = (view != null ? view.transform : owner.transform.root).GetComponentsInChildren<Transform>(true);
            var external = owner.GetComponentsInChildren<Transform>(true);
            var missing = new List<string>();
            foreach (var binding in layout.bindings) {
                var field = owner.GetType().GetField(binding.field, BindingFlags.Instance | BindingFlags.Public);
                if (field == null) throw new InvalidDataException("Unknown UI binding: " + owner.GetType().Name + "." + binding.field);
                var type = field.FieldType.IsArray ? field.FieldType.GetElementType() : field.FieldType;
                if (!typeof(UnityEngine.Object).IsAssignableFrom(type)) continue;
                var old = field.GetValue(owner);
                var values = field.FieldType.IsArray ? old as Array : null;
                bool changed = false;
                if (field.FieldType.IsArray && (values == null || values.Length != binding.names.Length)) {
                    var replacement = Array.CreateInstance(type, binding.names.Length);
                    if (values != null) Array.Copy(values, replacement, Math.Min(values.Length, replacement.Length));
                    values = replacement; changed = true;
                }
                for (int i = 0; i < binding.names.Length; i++) {
                    var value = (field.FieldType.IsArray ? values.GetValue(i) : old) as UnityEngine.Object;
                    if (value != null) continue;
                    value = Find(local, binding.names[i], type) ?? Find(external, binding.names[i], type);
                    if (value == null) missing.Add(binding.field + ": " + binding.names[i] + " (" + type.Name + ")");
                    else if (field.FieldType.IsArray) { values.SetValue(value, i); changed = true; }
                    else field.SetValue(owner, value);
                }
                if (changed) field.SetValue(owner, values);
            }
            if (missing.Count > 0)
                throw new InvalidDataException(owner.GetType().Name + " is missing authored UI objects: " + string.Join(", ", missing));
        }
        static UnityEngine.Object Find(Transform[] nodes, string name, Type type)
        {
            UnityEngine.Object found = null;
            foreach (var node in nodes) {
                if (node.name != name) continue;
                var candidate = type == typeof(GameObject) ? (UnityEngine.Object)node.gameObject : node.GetComponent(type);
                if (candidate == null) continue;
                if (found != null && found != candidate)
                    throw new InvalidDataException("Ambiguous authored UI object: " + name);
                found = candidate;
            }
            return found;
        }
    }
}
