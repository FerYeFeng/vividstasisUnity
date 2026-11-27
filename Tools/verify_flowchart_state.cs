using System;
using System.IO;
using System.Linq;
using System.Web.Script.Serialization;
using VividUnity;

public static class FlowchartVerification
{
    static int checks;
    static void Check(bool value, string label) { checks++; if (!value) throw new Exception(label); }
    public static void Main(string[] args)
    {
        try {
            var data = new JavaScriptSerializer().Deserialize<FlowchartDefinition>(File.ReadAllText(args[0]));
            var graph = new FlowchartState(data, 34, 17);
            Check(data.nodes.Length == 283 && graph.Nodes.Length == 276, "original variants retain explicit ids");
            Check(data.episodes.First(e => e.property == "ss_c1_e1_1").title == "Station (The Beginning)",
                "original story description data");
            Check(graph.Nodes[0].x == 160 && graph.Nodes[0].y == 670, "original chapter grid positions");
            Check(graph.Nodes[0].cameraY == -9 && graph.Nodes[1].cameraY == 1, "original camera offsets");
            Check(graph.Navigate(1, "R") == 2 && graph.Navigate(1, "U") == 0, "nearest row and column navigation");
            Check(graph.Navigate(7, "R") == 7, "explicit blocked navigation");
            foreach (var variant in data.nodes.GroupBy(n => n.id).Where(g => g.Count() > 1)) {
                var expected = variant.Last(n => n.Available(34, 17));
                Check(ReferenceEquals(graph.Nodes[variant.Key], expected), "later available variant " + variant.Key);
                var early = new FlowchartState(data, 0, 0);
                var first = variant.First();
                var available = variant.Where(n => n.Available(0, 0)).LastOrDefault() ?? first;
                Check(ReferenceEquals(early.Nodes[variant.Key], available), "early variant " + variant.Key);
            }
            Check(Enumerable.Range(1, 8).Select(graph.FastTravel).SequenceEqual(new[] {1,40,81,118,121,156,202,241}),
                "original chapter fast travel");
            Check(new FlowchartState(data, 0, 0).FastTravel(2) == -1, "early progress blocks chapter fast travel");
            Check(graph.Nodes[202].Destination(27) == "scene_story" &&
                graph.Nodes[202].Destination(28) == "rpg_unitynexus", "chapter seven story/room switch at progress 28");
            Check(graph.Nodes[202].RequiresWarning(27) && !graph.Nodes[202].RequiresWarning(28),
                "chapter seven room bypasses story warning");
            Check(graph.Nodes[55].RequiresWarning(34) && graph.Nodes[55].Destination(34) == "scene_story",
                "ordinary story warning remains active at full content unlock");
            Check(graph.Nodes[0].Destination(34) == "scene_opening_story" && !graph.Nodes[0].RequiresWarning(34),
                "prologue preserves room route");
            Check(!new FlowchartState(data,25.69f,0).Available(200) &&
                new FlowchartState(data,25.7f,0).Available(200), "fractional story threshold 25.7");
            Check(graph.Restore(-1) == 0 && graph.Restore(276) == 0 && graph.Restore(241) == 241,
                "restore clamps invalid saved selection");
            Check(graph.Nodes[118].HudFrame == 4 && graph.Nodes[202].HudFrame == 7 &&
                graph.Nodes[241].HudFrame == 8, "original ending and alpha HUD frames");
            Check(new[] {0f,3f,9f,15f,23f}.Select(FlowchartState.Music).SequenceEqual(
                new[] {"flowloop_1_true","flowloop_2_true","flowloop_3_true","flowloop_4_true","flowloop_5_true"}),
                "original music progress thresholds");
            // A locked nearest target must block movement rather than skip to a farther node.
            var fixture = new FlowchartDefinition { nodes = new[] {
                new FlowchartNode {id=0,x=0,y=0,navigation=Array.Empty<FlowchartNavigation>()},
                new FlowchartNode {id=1,x=30,y=0,storyCheck=4,navigation=Array.Empty<FlowchartNavigation>()},
                new FlowchartNode {id=2,x=60,y=0,navigation=Array.Empty<FlowchartNavigation>()}
            }};
            Check(new FlowchartState(fixture,0,0).Navigate(0,"R") == 0, "locked nearest node is not skipped");
            Console.WriteLine("PASS: " + checks + " original Flowchart data/navigation assertions.");
        }
        catch (Exception error) { Console.WriteLine("FAIL: " + error); Environment.ExitCode=1; }
    }
}
