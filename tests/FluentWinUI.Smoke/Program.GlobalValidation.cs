using FluentWinUI.Core;
using F = FluentWinUI.Core.Fluent;

namespace FluentWinUI.Smoke;

internal static partial class Program
{
    private static void CheckGlobalValidation()
    {
        CheckRejected("Apply root", s => F.Text("Hola").Place(left: 8).Apply(s));
        CheckRejected("Mount root", s => s.Mount(F.Text("Hola").Place(left: 8)));
        CheckRejected("Popup root", s => s.ShowPopup(F.Text("Hola").Place(left: 8)));
        CheckRejected("VStack child", s => s.Mount(F.VStack(F.Text("Hola").Place(left: 8))));
        CheckRejected("Back root", s => s.Mount(F.Panel().Back(F.Text("Hola").Place(left: 8))));
        var valid = new RenderScene();
        valid.Mount(F.Panel().Child(F.Text("Hola", id: "placed").Place(left: 8, top: 5)).Overlay());
        valid.Arrange(320, 240);
        Require(valid.Boxes.Length == 2 && FindBox(valid, "placed").Bounds.X == 8 && FindBox(valid, "placed").Bounds.Y == 5,
            "Choosing Overlay after Child must remain valid.");
        valid.Mount(F.Panel().VStack().AtWidth(w => w >= 240, x => x.Overlay()).Child(
            F.Text("Hola", id: "conditional").VisibleWhen(w => w >= 240).Place(left: 8)));
        valid.Arrange(180, 200);
        Require(valid.Boxes.Length == 1, "A conditional placed child can collapse in a non-Overlay breakpoint.");
        valid.Arrange(320, 240);
        Require(valid.Boxes.Length == 2 && FindBox(valid, "conditional").Bounds.X == 8,
            "A conditionally visible child anchors in its Overlay breakpoint.");
        valid.Mount(F.Panel().Size(160, 100).Back(F.Overlay(F.Text("Rear", id: "rear").Place(left: 4))).Flipped());
        valid.Arrange(180, 120);
        Require(FindBox(valid, "rear").Node.IsPlaneVisible, "An Overlay inside the back face still accepts Place.");

        ExpectPlaceFailure(() => F.VirtualTextList("v", 4, 32, _ => "Hello", F.Text("", id: "row").Place(left: 8)));
        foreach (bool keyed in new[] { false, true })
        {
            bool invalid = true;
            int calls = 0;
            var scene = new RenderScene();
            FluentElement Row(int i)
            {
                calls++;
                var row = F.Text("Row " + i, id: "r" + i);
                return i == 0 && invalid ? row.Place(left: 8) : row;
            }
            scene.Mount((keyed ? F.List("list", new[] { 0, 1, 2 }, Row, 32, i => i) :
                F.VirtualList("list", 3, 32, Row)).Size(160, 100));
            ExpectPlaceFailure(() => scene.Arrange(180, 120));
            int failedCalls = calls;
            invalid = false;
            scene.Arrange(180, 120);
            Require(calls > failedCalls && scene.Boxes.ToArray().Any(b => b.Node.Text == "Row 0"),
                "A failed virtual row must not poison its retained slot; a corrected factory is retried.");
        }

        // One compact factory import: visible label versus explicit legacy identity.
        var draft = new State<string>("Pendiente");
        int saved = 0;
        var dx = new RenderScene();
        dx.Mount(F.VStack(gap: 12, F.Text(draft, id: "status"), F.Button("Guardar", Save),
            FluentElement.Button("legacy-id").Text("Legacy")));
        dx.Arrange(300, 200);
        var button = FindBox(dx, "Guardar");
        Require(button.Node.Text == "Guardar" && dx.Activate(button.Node) && saved == 1,
            "Compact Button label and inferred ID agree; State changes in its named handler.");
        dx.Arrange(300, 200);
        Require(FindBox(dx, "status").Node.Text == "Guardado" && FindBox(dx, "legacy-id").Node.Text == "Legacy", "Compact and legacy factory contracts coexist.");
        void Save() { saved++; draft.Value = "Guardado"; }

        CaptureRollbackProperties(0xBADC0FFEu, 48);
        Console.WriteLine("Global validation: 5 transactional rejects, 3 independent virtual-row retries, responsive/Back positives, compact DX and 48 deterministic sibling rollback cases.");

        static void CheckRejected(string name, Action<RenderScene> invalid)
        {
            var scene = new RenderScene();
            scene.Mount(F.Button("Keep", id: "old")); scene.Arrange(320, 240);
            var node = scene.Boxes[0].Node; scene.FocusNode(node);
            ExpectPlaceFailure(() => invalid(scene));
            scene.Arrange(320, 240);
            Require(scene.Boxes.Length == 1 && ReferenceEquals(scene.Boxes[0].Node, node) && scene.Focused == node && !scene.IsPopupOpen,
                name + " must reject without mutating the previous composition/focus.");
        }

        static void ExpectPlaceFailure(Action action)
        {
            bool rejected = false;
            try { action(); } catch (InvalidOperationException ex) { rejected = ex.Message.Contains("Place", StringComparison.Ordinal); }
            Require(rejected, "Invalid Place should report the Overlay parent contract immediately.");
        }

        static void CaptureRollbackProperties(uint seed, int count)
        {
            uint rng = seed;
            int Next(int max) { rng ^= rng << 13; rng ^= rng >> 17; rng ^= rng << 5; return (int)(rng % (uint)max); }
            for (int i = 0; i < count; i++)
            {
                int siblings = 1 + Next(65), duplicate = Next(siblings);
                var parent = F.Panel("root");
                for (int j = 0; j < siblings; j++) parent.Child(F.Panel("id-" + j).Height(2));
                bool rejected = false;
                try { parent.Child(F.Panel("temporary").Height(2), F.Panel("id-" + duplicate)); }
                catch (InvalidOperationException) { rejected = true; }
                Require(rejected, $"seed {seed}, case {i}: duplicate must reject.");
                parent.Child(F.Panel("temporary").Height(2)); // rollback also resets the lazy index
                var s = new RenderScene(); s.Mount(parent); s.Arrange(100, 900);
                Require(s.Boxes.Length == siblings + 2 && s.Boxes.ToArray().Count(b => b.Node.Id == "temporary") == 1,
                    $"seed {seed}, case {i}: rollback must not alter siblings or poison the sibling index.");
            }
        }
    }
}
