using System;
using UnityEngine;

namespace Devices
{
    /// <summary>Which devices an app shows up on.</summary>
    [Flags]
    public enum DeviceKind
    {
        /// <summary>The laptop in the apartment (walk up to it, Interact).</summary>
        Laptop = 1,
        /// <summary>The holo armband on the hunter's left wrist (Armband key, B by default): apps on a hologram.</summary>
        Armband = 2,
        Both = Laptop | Armband,
    }

    /// <summary>Built-in painted app icons (or override <see cref="DeviceApp.CustomIcon"/> with your own sprite).</summary>
    public enum AppGlyph { Generic, Target, Bank, Notes, Radar, Mail, Gear, Map, Chat, Shop, Shield, Phone, Medical, Car, Music, Camera }

    /// <summary>
    /// Base class for every laptop / armband app.
    ///
    /// To add an app, create a new C# script anywhere in Assets with a class that derives from DeviceApp
    /// (see <c>Devices/Scripts/Apps/NotesApp.cs</c> for a small, complete example, or copy
    /// <c>Devices/Scripts/Apps/AppTemplate.cs.txt</c>). It is found automatically and appears on the home screen of
    /// the laptop and the armband hologram - there is nothing to register.
    ///
    ///   public class MyApp : DeviceApp
    ///   {
    ///       public override string Name => "My App";
    ///       public override void OnOpen()
    ///       {
    ///           DeviceUI.Text(Root, "Hello!", DeviceFonts.Display, 40, Color.white, TextAnchor.MiddleCenter).rectTransform.FillParent();
    ///       }
    ///   }
    ///
    /// Build your UI under <see cref="Root"/> in <see cref="OnOpen"/> (it fills the device screen below the status
    /// bar). <see cref="DeviceUI"/> has helpers for text, buttons, input fields and scrolling lists.
    /// Add [HiddenApp] to keep a DeviceApp class off the home screen.
    /// </summary>
    public abstract class DeviceApp
    {
        // ------------------------------------------------------------------ what it looks like on the home screen

        /// <summary>Name under the icon and in the status bar.</summary>
        public abstract string Name { get; }

        /// <summary>Optional one-line description (shown under the name on the armband's home screen).</summary>
        public virtual string Description => "";

        /// <summary>
        /// Optional small number on the icon (unread messages, contracts ready...). 0 = none. Read every time the
        /// home screen is shown.
        /// </summary>
        public virtual int Badge => 0;

        /// <summary>Icon tile colour.</summary>
        public virtual Color AccentColor => new Color(0.35f, 0.8f, 1f);

        /// <summary>Painted icon used when <see cref="CustomIcon"/> is null.</summary>
        public virtual AppGlyph Glyph => AppGlyph.Generic;

        /// <summary>Your own icon sprite (optional).</summary>
        public virtual Sprite CustomIcon => null;

        /// <summary>Lower numbers come first on the home screen.</summary>
        public virtual int Order => 100;

        /// <summary>Which devices this app is installed on.</summary>
        public virtual DeviceKind Devices => DeviceKind.Both;

        /// <summary>Background colour behind the app (the app can of course draw its own).</summary>
        public virtual Color BackgroundColor => new Color(0.035f, 0.05f, 0.07f, 1f);

        // ------------------------------------------------------------------ runtime (set by the device)

        /// <summary>The device this app is running on (go home, close, launch other apps, toasts).</summary>
        public DeviceScreen Device { get; internal set; }

        /// <summary>Build your UI under this. It is destroyed when the app closes.</summary>
        public RectTransform Root { get; internal set; }

        /// <summary>Laptop or Armband.</summary>
        public DeviceKind RunningOn => Device != null ? Device.Kind : DeviceKind.Laptop;

        /// <summary>Running on the armband (a see-through hologram over the world).</summary>
        public bool OnArmband => RunningOn == DeviceKind.Armband;

        // ------------------------------------------------------------------ lifecycle

        /// <summary>The app was opened: build the UI under <see cref="Root"/>.</summary>
        public virtual void OnOpen() { }

        /// <summary>Every frame while the app is on screen.</summary>
        public virtual void OnUpdate() { }

        /// <summary>The app is closing (home button, device closed, another app launched).</summary>
        public virtual void OnClose() { }

        /// <summary>
        /// Esc / back was pressed. Return true if the app handled it (e.g. went back a page);
        /// return false to go back to the home screen.
        /// </summary>
        public virtual bool OnBack() => false;

        /// <summary>Optional launch argument (e.g. which page to open), from <see cref="DeviceScreen.Launch(string, string)"/>.</summary>
        public string LaunchArgument { get; internal set; }
    }

    /// <summary>Keeps a <see cref="DeviceApp"/> class off the laptop / armband home screen.</summary>
    [AttributeUsage(AttributeTargets.Class)]
    public sealed class HiddenAppAttribute : Attribute { }
}
