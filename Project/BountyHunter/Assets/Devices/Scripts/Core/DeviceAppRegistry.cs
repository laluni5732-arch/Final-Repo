using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace Devices
{
    /// <summary>
    /// Finds every <see cref="DeviceApp"/> subclass in the project (no registration needed) and creates
    /// fresh app instances for a device. You can also add apps from code with <see cref="Register"/>.
    /// </summary>
    public static class DeviceAppRegistry
    {
        static List<Type> _types;
        static readonly List<Func<DeviceApp>> Extra = new List<Func<DeviceApp>>();

        /// <summary>Adds an app from code (for apps that need constructor arguments).</summary>
        public static void Register(Func<DeviceApp> factory)
        {
            if (factory != null) Extra.Add(factory);
        }

        /// <summary>All app classes found in the project.</summary>
        public static IReadOnlyList<Type> AppTypes
        {
            get
            {
                if (_types == null) Scan();
                return _types;
            }
        }

        static void Scan()
        {
            _types = new List<Type>();
            foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
            {
                string n = asm.GetName().Name;
                if (n.StartsWith("System") || n.StartsWith("Unity") || n.StartsWith("mscorlib") || n.StartsWith("Mono.") ||
                    n.StartsWith("netstandard") || n.StartsWith("nunit") || n.StartsWith("JetBrains") || n.StartsWith("Bee.")) continue;
                Type[] types;
                try { types = asm.GetTypes(); }
                catch (ReflectionTypeLoadException e) { types = e.Types; }
                foreach (var t in types)
                {
                    if (t == null || t.IsAbstract || !typeof(DeviceApp).IsAssignableFrom(t)) continue;
                    if (t.IsDefined(typeof(HiddenAppAttribute), false)) continue;
                    if (t.GetConstructor(Type.EmptyTypes) == null) continue;
                    _types.Add(t);
                }
            }
        }

        /// <summary>New instances of every app installed on <paramref name="kind"/>, in home-screen order.</summary>
        public static List<DeviceApp> CreateApps(DeviceKind kind)
        {
            var list = new List<DeviceApp>();
            foreach (var t in AppTypes)
            {
                try
                {
                    var app = (DeviceApp)Activator.CreateInstance(t);
                    if ((app.Devices & kind) != 0) list.Add(app);
                }
                catch (Exception e) { Debug.LogException(e); }
            }
            foreach (var f in Extra)
            {
                try
                {
                    var app = f();
                    if (app != null && (app.Devices & kind) != 0) list.Add(app);
                }
                catch (Exception e) { Debug.LogException(e); }
            }
            list.Sort((a, b) => a.Order != b.Order ? a.Order.CompareTo(b.Order) : string.CompareOrdinal(a.Name, b.Name));
            return list;
        }
    }
}
