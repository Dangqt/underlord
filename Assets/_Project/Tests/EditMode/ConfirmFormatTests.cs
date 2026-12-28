#if UNITY_EDITOR
// UNITY_EDITOR guard: ConfirmFormat lives in Scripts/Gameplay/Economy/ConfirmFormat.cs (namespace
// Underlord.UI, assembly UL.Gameplay, pure BCL). Tools/CoreVerifier compiles Tests/EditMode/**
// engine-free WITHOUT the gameplay assembly, so this file is compiled out there; Tools/WarRoomVerifier
// + Unity's EditMode Test Runner compile it in.
using System;
using NUnit.Framework;
using Underlord.UI;

namespace Underlord.Core.Tests
{
    /// <summary>Pure tests for ConfirmFormat (T-56 confirm popup copy + row rules).</summary>
    [TestFixture]
    public class ConfirmFormatTests
    {
        private static ConfirmRequest Req(string title = "Overwrite slot?", string message = "Slot 2 holds Day 3 · 07:00 — this cannot be undone. ALL OF IT.",
            string confirmLabel = "Overwrite", bool danger = true, string cancelLabel = "Cancel", Action onConfirm = null)
        {
            return ConfirmFormat.Make(title, message, confirmLabel, onConfirm, danger, cancelLabel);
        }

        [Test]
        public void IndexesAndOrder_AreCancelThenConfirm()
        {
            Assert.AreEqual(2, ConfirmFormat.RowCount);
            Assert.AreEqual(0, ConfirmFormat.CancelIndex);
            Assert.AreEqual(1, ConfirmFormat.ConfirmIndex);
            Assert.AreEqual("cancel", ConfirmFormat.RowId(ConfirmFormat.CancelIndex));
            Assert.AreEqual("confirm", ConfirmFormat.RowId(ConfirmFormat.ConfirmIndex));
            Assert.AreEqual("", ConfirmFormat.RowId(2));
            Assert.AreEqual("", ConfirmFormat.RowId(-1));
        }

        [Test]
        public void DefaultIndex_DangerSelectsCancel()
        {
            Assert.AreEqual(ConfirmFormat.CancelIndex, ConfirmFormat.DefaultIndex(true), "destructive -> Cancel");
            Assert.AreEqual(ConfirmFormat.ConfirmIndex, ConfirmFormat.DefaultIndex(false), "non-destructive -> Confirm");
            Assert.AreEqual(ConfirmFormat.CancelIndex, ConfirmFormat.DefaultSelected(Req(danger: true)));
            Assert.AreEqual(ConfirmFormat.ConfirmIndex, ConfirmFormat.DefaultSelected(Req(danger: false)));
        }

        [Test]
        public void Make_KeepsCopyCallbackAndDanger()
        {
            int called = 0;
            Action cb = delegate { called++; };
            ConfirmRequest r = ConfirmFormat.Make("Overwrite slot?", "Slot 2 holds Day 3 · 07:00 — this cannot be undone.", "Overwrite", cb, true);
            Assert.AreEqual("Overwrite slot?", r.title);
            Assert.AreEqual("Slot 2 holds Day 3 · 07:00 — this cannot be undone.", r.message);
            Assert.AreEqual("Overwrite", r.confirmLabel);
            Assert.AreEqual("Cancel", r.cancelLabel, "cancelLabel defaults to Cancel");
            Assert.IsTrue(r.danger);
            Assert.AreEqual(cb, r.onConfirm);
            cb();
            Assert.AreEqual(1, called);
        }

        [Test]
        public void Make_CustomCancelLabelAndNoDanger()
        {
            ConfirmRequest r = ConfirmFormat.Make("Leave?", "Abandon the sale?", "Leave", null, false, "Stay");
            Assert.AreEqual("Stay", r.cancelLabel);
            Assert.AreEqual("Leave", r.confirmLabel);
            Assert.IsFalse(r.danger);
            Assert.IsNull(r.onConfirm, "null callback allowed");
            Assert.AreEqual(ConfirmFormat.ConfirmIndex, ConfirmFormat.DefaultSelected(r));
        }

        [Test]
        public void Make_EmptyAndNullCopyFallBack()
        {
            ConfirmRequest r = ConfirmFormat.Make(null, null, "   ", null);
            Assert.AreEqual("Confirm", ConfirmFormat.Title(r));
            Assert.AreEqual("", ConfirmFormat.Message(r));
            Assert.AreEqual("Confirm", ConfirmFormat.ConfirmLabel(r));
            Assert.AreEqual("Cancel", ConfirmFormat.CancelLabel(r));
            Assert.AreEqual(ConfirmFormat.DefaultCancelLabel, r.cancelLabel);
            ConfirmRequest blank = ConfirmFormat.Make("  ", "msg", "", null, false, "  ");
            Assert.AreEqual("Confirm", ConfirmFormat.Title(blank));
            Assert.AreEqual("Cancel", ConfirmFormat.CancelLabel(blank), "blank cancelLabel falls back to Cancel");
            Assert.AreEqual("Confirm", ConfirmFormat.ConfirmLabel(blank));
        }

        [Test]
        public void Make_TrimsWhitespace()
        {
            ConfirmRequest r = ConfirmFormat.Make("  Overwrite slot?  ", "  holds  ", "  Overwrite  ", null, true, "  Keep  ");
            Assert.AreEqual("Overwrite slot?", r.title);
            Assert.AreEqual("holds", ConfirmFormat.Message(r));
            Assert.AreEqual("Overwrite", ConfirmFormat.ConfirmLabel(r));
            Assert.AreEqual("Keep", ConfirmFormat.CancelLabel(r));
        }

        [Test]
        public void RowLabel_CancelConfirmAndOutOfRange()
        {
            ConfirmRequest r = Req();
            Assert.AreEqual("Cancel", ConfirmFormat.RowLabel(r, ConfirmFormat.CancelIndex));
            Assert.AreEqual("Overwrite", ConfirmFormat.RowLabel(r, ConfirmFormat.ConfirmIndex));
            Assert.AreEqual("", ConfirmFormat.RowLabel(r, 2));
            Assert.AreEqual("", ConfirmFormat.RowLabel(r, -1));
        }

        [Test]
        public void RowText_SelectedMarker()
        {
            ConfirmRequest r = Req();
            Assert.AreEqual("> Cancel", ConfirmFormat.RowText(r, 0, true));
            Assert.AreEqual("Cancel", ConfirmFormat.RowText(r, 0, false));
            Assert.AreEqual("> Overwrite", ConfirmFormat.RowText(r, 1, true));
            Assert.AreEqual("Overwrite", ConfirmFormat.RowText(r, 1, false));
            Assert.AreEqual("", ConfirmFormat.RowText(r, 5, true));
        }

        [Test]
        public void RowNodeNames()
        {
            Assert.AreEqual("CONFIRM_Cancel", ConfirmFormat.RowNodeName(0));
            Assert.AreEqual("CONFIRM_Confirm", ConfirmFormat.RowNodeName(1));
            Assert.AreEqual("", ConfirmFormat.RowNodeName(2));
            Assert.AreEqual("CONFIRM_Cancel_Label", ConfirmFormat.RowLabelNodeName(0));
            Assert.AreEqual("CONFIRM_Confirm_Label", ConfirmFormat.RowLabelNodeName(1));
            Assert.AreEqual("CONFIRM_Cancel_Select", ConfirmFormat.RowSelectNodeName(0));
            Assert.AreEqual("CONFIRM_Confirm_Select", ConfirmFormat.RowSelectNodeName(1));
            Assert.AreEqual("", ConfirmFormat.RowLabelNodeName(9));
            Assert.AreEqual("", ConfirmFormat.RowSelectNodeName(-1));
        }

        [Test]
        public void NextIndex_WrapsWithinTwoRows()
        {
            Assert.AreEqual(1, ConfirmFormat.NextIndex(0, 1));
            Assert.AreEqual(0, ConfirmFormat.NextIndex(1, 1));
            Assert.AreEqual(1, ConfirmFormat.NextIndex(0, -1));
            Assert.AreEqual(0, ConfirmFormat.NextIndex(1, -1));
            Assert.AreEqual(0, ConfirmFormat.NextIndex(0, 2));
            Assert.AreEqual(0, ConfirmFormat.NextIndex(0, 0));
            Assert.AreEqual(0, ConfirmFormat.NextIndex(2, 0));
            Assert.AreEqual(0, ConfirmFormat.NextIndex(-2, 0));
        }

        [Test]
        public void IsConfirmRow_AndIsCancelRow()
        {
            Assert.IsTrue(ConfirmFormat.IsConfirmRow(1));
            Assert.IsFalse(ConfirmFormat.IsConfirmRow(0));
            Assert.IsTrue(ConfirmFormat.IsCancelRow(0));
            Assert.IsFalse(ConfirmFormat.IsCancelRow(1));
        }

        [Test]
        public void ToneOf_DangerIsDanger()
        {
            Assert.AreEqual(ConfirmTone.Danger, ConfirmFormat.ToneOf(true));
            Assert.AreEqual(ConfirmTone.Normal, ConfirmFormat.ToneOf(false));
            Assert.AreEqual(ConfirmTone.Danger, ConfirmFormat.ToneOf(Req(danger: true)));
            Assert.AreEqual(ConfirmTone.Normal, ConfirmFormat.ToneOf(Req(danger: false)));
            Assert.AreEqual(ConfirmTone.Normal, ConfirmFormat.ToneOf(default(ConfirmRequest)));
        }

        [Test]
        public void HintAndLimits()
        {
            Assert.AreEqual("[W/S] choose · [Enter] confirm · [Esc] cancel", ConfirmFormat.Hint);
            Assert.AreEqual(48, ConfirmFormat.TitleMaxChars);
            Assert.AreEqual(120, ConfirmFormat.MessageMaxChars);
            Assert.AreEqual(18, ConfirmFormat.ButtonMaxChars);
        }

        [Test]
        public void Title_ClipsAt48()
        {
            string longTitle = new string('A', 80);
            ConfirmRequest r = ConfirmFormat.Make(longTitle, "m", "ok", null);
            string title = ConfirmFormat.Title(r);
            Assert.AreEqual(48, title.Length);
            Assert.IsTrue(title.EndsWith("…", StringComparison.Ordinal));
            Assert.AreEqual(48, r.title.Length, "Make clips too");
        }

        [Test]
        public void Message_ClipsAt120()
        {
            string longMessage = new string('m', 300);
            ConfirmRequest r = ConfirmFormat.Make("t", longMessage, "ok", null);
            string message = ConfirmFormat.Message(r);
            Assert.AreEqual(120, message.Length);
            Assert.IsTrue(message.EndsWith("…", StringComparison.Ordinal));
            ConfirmRequest raw = default(ConfirmRequest);
            raw.message = longMessage;
            Assert.AreEqual(120, ConfirmFormat.Message(raw).Length, "raw request clipped on read");
        }

        [Test]
        public void ButtonLabels_ClipAt18()
        {
            ConfirmRequest r = ConfirmFormat.Make("t", "m", "Overwrite everything now!", null, true, "Keep it all exactly");
            Assert.AreEqual(18, ConfirmFormat.ConfirmLabel(r).Length);
            Assert.IsTrue(ConfirmFormat.ConfirmLabel(r).EndsWith("…", StringComparison.Ordinal));
            Assert.AreEqual(18, ConfirmFormat.CancelLabel(r).Length);
            Assert.IsTrue(ConfirmFormat.CancelLabel(r).EndsWith("…", StringComparison.Ordinal));
        }

        [Test]
        public void Clip_EdgesAndNull()
        {
            Assert.AreEqual("abc", ConfirmFormat.Clip("abc", 5));
            Assert.AreEqual("abcd…", ConfirmFormat.Clip("abcdef", 5));
            Assert.AreEqual("…", ConfirmFormat.Clip("abcdef", 1));
            Assert.AreEqual("", ConfirmFormat.Clip("abcdef", 0));
            Assert.AreEqual("", ConfirmFormat.Clip("abcdef", -3));
            Assert.AreEqual("", ConfirmFormat.Clip(null, 5));
        }

        [Test]
        public void CleanAndValueOr_AreNullSafe()
        {
            Assert.AreEqual("", ConfirmFormat.Clean(null));
            Assert.AreEqual("x", ConfirmFormat.Clean("  x  "));
            Assert.AreEqual("fb", ConfirmFormat.ValueOr(null, "fb"));
            Assert.AreEqual("fb", ConfirmFormat.ValueOr("   ", "fb"));
            Assert.AreEqual("v", ConfirmFormat.ValueOr(" v ", "fb"));
            Assert.AreEqual("", ConfirmFormat.ValueOr(null, null));
        }

        [Test]
        public void DefaultRequest_IsSafe()
        {
            ConfirmRequest r = default(ConfirmRequest);
            Assert.AreEqual("Confirm", ConfirmFormat.Title(r));
            Assert.AreEqual("", ConfirmFormat.Message(r));
            Assert.AreEqual("Cancel", ConfirmFormat.RowLabel(r, 0));
            Assert.AreEqual("Confirm", ConfirmFormat.RowLabel(r, 1));
            Assert.AreEqual("> Cancel", ConfirmFormat.RowText(r, 0, true));
            Assert.AreEqual(ConfirmFormat.ConfirmIndex, ConfirmFormat.DefaultSelected(r), "default danger false -> Confirm");
            Assert.IsNull(r.onConfirm);
        }
    }
}
#endif
