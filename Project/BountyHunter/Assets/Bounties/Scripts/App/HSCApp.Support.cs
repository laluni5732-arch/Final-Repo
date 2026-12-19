using System;
using Devices;
using UnityEngine;
using UnityEngine.UI;

namespace Bounties
{
    public partial class HSCApp
    {
        // Contact details shown on the page (same as the HSC website).
        public static string SupportName = "LEAH";
        public static string SupportEmail = "support@example.com";
        public static string SupportPhone = "(555) 555-0100";
        public static string SupportHours = "Mon-Fri // 9:00 AM-5:00 PM";

        bool _appointmentOpen;
        InputField _apptReason;
        string _apptSlot = "MORNING";

        /// <summary>True while the user is typing an appointment request (don't rebuild under them).</summary>
        bool SupportFormBusy => _page == Page.Support && _apptReason != null && _apptReason.isFocused;

        void BuildSupport(RectTransform c)
        {
            _apptReason = null;
            // Centred column like the website.
            var holder = DeviceUI.Rect(c, "Support");
            var hl = DeviceUI.HStack(holder, 0f, null, TextAnchor.UpperCenter);
            hl.childForceExpandWidth = false;
            hl.childControlHeight = true;
            hl.childForceExpandHeight = false;

            var p = HSCTheme.AutoPanel(holder, new RectOffset(52, 52, 52, 46), 14f, DeviceUI.Hex("#081723"), HSCTheme.Border, "Customer Service");
            p.Layout(-1f, Mathf.Min(1120f, ContentWidth));
            HSCTheme.Label(p, "HSC SUPPORT NETWORK // CUSTOMER SERVICE");
            HSCTheme.Heading(p, "CUSTOMER SERVICE", 50).Layout(-1f, -1f, -1f, -1f, 66f);
            HSCTheme.Body(p, "Need help with an HSC record, case access, or account issue? Contact the support desk below or request an appointment.", 19);

            var grid = DeviceUI.Rect(p, "Contact Grid");
            grid.Layout(226f);
            var g = grid.gameObject.AddComponent<GridLayoutGroup>();
            float cw = (Mathf.Min(1120f, ContentWidth) - 104f - 14f) * 0.5f;
            g.cellSize = new Vector2(cw, 106f);
            g.spacing = new Vector2(14f, 14f);
            g.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            g.constraintCount = 2;
            InfoBox(grid, "CONTACT NAME", SupportName);
            InfoBox(grid, "EMAIL", SupportEmail);
            InfoBox(grid, "PHONE", SupportPhone);
            InfoBox(grid, "HOURS", SupportHours);

            var gap = DeviceUI.Rect(p, "Gap");
            gap.Layout(10f);
            var buttons = DeviceUI.Rect(p, "Buttons");
            buttons.Layout(42f);
            DeviceUI.HStack(buttons);
            var mk = DeviceUI.Button(buttons, DeviceUI.Track(_appointmentOpen ? "CANCEL REQUEST" : "MAKE APPOINTMENT"), new ButtonLook
            {
                bg = DeviceUI.Hex("#0b2131"), bgHover = DeviceUI.Hex("#11304a"), bgPressed = DeviceUI.Hex("#174060"), border = HSCTheme.Cyan, text = HSCTheme.Ice,
            }, () => { _appointmentOpen = !_appointmentOpen; Rebuild(); }, DeviceFonts.Display, 11);
            mk.Layout(-1f, 200f);
            var note = HSCTheme.Body(p, "Submitting an appointment request sends an email alert to the customer service email listed above.", 14, DeviceUI.Hex("#4fa8d6"));
            note.Layout(-1f, -1f, -1f, -1f, 18f);

            if (_appointmentOpen) BuildAppointmentForm(p);
        }

        static void InfoBox(RectTransform parent, string label, string value)
        {
            var box = DeviceUI.Panel(parent, DeviceUI.Hex("#081620"), HSCTheme.Border, label);
            var l = DeviceUI.Text(box.transform, DeviceUI.Track(label), DeviceFonts.Display, 10, HSCTheme.Cyan, TextAnchor.UpperLeft);
            l.rectTransform.FillParent(18f, 22f, 10f, 0f);
            var v = DeviceUI.Text(box.transform, value, DeviceFonts.Display, 15, HSCTheme.Ice, TextAnchor.UpperLeft);
            v.rectTransform.FillParent(18f, 44f, 10f, 0f);
        }

        void BuildAppointmentForm(RectTransform p)
        {
            HSCTheme.Divider(p);
            HSCTheme.Label(p, "APPOINTMENT REQUEST");
            var reasonBlock = DeviceUI.Rect(p, "Reason");
            reasonBlock.Layout(52f);
            _apptReason = DeviceUI.Input(reasonBlock, "What do you need help with?", HSCTheme.Input, false, 19, 120);
            ((RectTransform)_apptReason.transform).FillParent();

            var slotLbl = DeviceUI.Text(p, DeviceUI.Track("PREFERRED TIME"), DeviceFonts.Display, 10, HSCTheme.Dim, TextAnchor.UpperLeft);
            slotLbl.Layout(18f);
            var slots = DeviceUI.Rect(p, "Slots");
            slots.Layout(40f);
            DeviceUI.HStack(slots, 10f);
            foreach (var s in new[] { "MORNING", "AFTERNOON", "EVENING" })
            {
                bool on = _apptSlot == s;
                var slot = s;
                var b = DeviceUI.Button(slots, DeviceUI.Track(s), on ? HSCTheme.Primary : HSCTheme.Ghost, () =>
                {
                    _apptSlot = slot;
                    string typed = _apptReason != null ? _apptReason.text : "";
                    Rebuild();
                    if (_apptReason != null) _apptReason.text = typed;
                }, DeviceFonts.Display, 10);
                b.Layout(-1f, 170f);
            }
            var send = DeviceUI.Rect(p, "Send");
            send.Layout(44f);
            DeviceUI.HStack(send);
            var sb = DeviceUI.Button(send, DeviceUI.Track("SEND REQUEST"), HSCTheme.Danger, SendAppointment, DeviceFonts.Display, 11);
            sb.Layout(-1f, 220f);
        }

        void SendAppointment()
        {
            var acc = NetAccounts.Current;
            string reason = _apptReason != null ? _apptReason.text.Trim() : "";
            if (reason.Length < 3)
            {
                DeviceSounds.Deny();
                Toast("Tell support what you need help with.", HSCTheme.RedText);
                return;
            }
            int id = UnityEngine.Random.Range(1000, 9999);
            if (acc != null)
            {
                int.TryParse(acc.Get("hsc.appointments", "0"), out int count);
                acc.Set("hsc.appointments", (count + 1).ToString());
                acc.Set("hsc.lastAppointment", $"A-{id} // {_apptSlot} // {reason}");
                NetAccounts.Save();
            }
            _appointmentOpen = false;
            DeviceSounds.Success();
            Toast($"Request A-{id} sent. {SupportName.Substring(0, 1)}{SupportName.Substring(1).ToLowerInvariant()} will contact you ({_apptSlot.ToLowerInvariant()}). Alert emailed to {SupportEmail}.", HSCTheme.Cyan);
            Rebuild();
        }
    }
}
