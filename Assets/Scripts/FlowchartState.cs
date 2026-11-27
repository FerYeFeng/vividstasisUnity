using System;
using System.Collections.Generic;

namespace VividUnity
{
    [Serializable] public sealed class FlowchartNavigation
    {
        public string direction;
        public int target;
    }
    [Serializable] public sealed class FlowchartNode
    {
        public int id, chapter, type, warning;
        public float x, y, cost, cameraX, cameraY, storyCheck, alphaCheck;
        public string property, storyFlag, storyHint;
        public bool storyCost, infoAbove;
        public int[] prerequisites;
        public FlowchartNavigation[] navigation;
        public bool Available(float story, float alpha) => story >= storyCheck && alpha >= alphaCheck;
        public bool OpensStory(float progress) => type == 1 || type == 4 || type == 5 || type == 7 || type == 9 ||
            type == 8 && progress < 28;
        public bool RequiresWarning(float progress) => OpensStory(progress) && warning >= 0;
        public string Destination(float progress) => OpensStory(progress) ? "scene_story" :
            type == 8 ? "rpg_unitynexus" : property;
        public OriginalMenuEntry RoomEntry(float progress) => new OriginalMenuEntry {
            title = "Node Flowchart", destination = Destination(progress), action = "room",
            episode = OpensStory(progress) ? property : ""
        };
        public int HudFrame
        {
            get
            {
                switch (chapter) {
                    case 1: return 1;
                    case 2: return 2;
                    case 3: return 3 + (id >= 118 && id <= 120 ? 1 : 0);
                    case 4: return 5;
                    case 5: return 6 + (id == 202 || id == 233 || id >= 235 && id <= 239 || id == 269 ? 1 : 0);
                    case 6: return 8;
                    case 7: return 9;
                    default: return 0;
                }
            }
        }
    }
    [Serializable] public sealed class FlowchartDefinition
    {
        public FlowchartNode[] nodes;
        public FlowchartEpisode[] episodes;
        public string sourceSha256;
    }
    [Serializable] public sealed class FlowchartEpisode
    {
        public string property, episode, title, description1, description2, content1, content2;
        public bool contentAlert;
    }
    public sealed class FlowchartState
    {
        public readonly FlowchartNode[] Nodes;
        public readonly float Story, Alpha;
        public FlowchartState(FlowchartDefinition definition, float story, float alpha)
        {
            Story = story; Alpha = alpha;
            int maximum = -1;
            foreach (var node in definition.nodes) maximum = Math.Max(maximum, node.id);
            Nodes = new FlowchartNode[maximum + 1];
            foreach (var node in definition.nodes)
                if (node.Available(story, alpha) || Nodes[node.id] == null) Nodes[node.id] = node;
            foreach (var node in Nodes)
                if (node == null) throw new InvalidOperationException("Flowchart node indices are incomplete.");
        }
        public int Restore(int saved) => Available(saved) ? saved : 0;
        public bool Available(int id) => id >= 0 && id < Nodes.Length && Nodes[id].Available(Story, Alpha);
        public int Navigate(int current, string direction)
        {
            if (!Available(current)) return Restore(current);
            var node = Nodes[current];
            foreach (var nav in node.navigation)
                if (nav.direction == direction) return Available(nav.target) ? nav.target : current;
            int closest = -1;
            float distance = float.PositiveInfinity;
            foreach (var other in Nodes) {
                float delta;
                switch (direction) {
                    case "L": if (other.y != node.y) continue; delta = node.x - other.x; break;
                    case "R": if (other.y != node.y) continue; delta = other.x - node.x; break;
                    case "U": if (other.x != node.x) continue; delta = node.y - other.y; break;
                    case "D": if (other.x != node.x) continue; delta = other.y - node.y; break;
                    default: throw new ArgumentException("Unknown flowchart direction.", nameof(direction));
                }
                if (delta > 0 && delta < distance) { distance = delta; closest = other.id; }
            }
            // Original navigation tests availability after choosing the nearest node.
            return Available(closest) ? closest : current;
        }
        public int FastTravel(int chapter)
        {
            int[] points = { 1, 40, 81, 118, 121, 156, 202 };
            int[] thresholds = { 0, 4, 10, 15, 17, 24, 27 };
            if (chapter == 8) return Story >= 34 && Alpha >= 1 && Available(241) ? 241 : -1;
            if (chapter < 1 || chapter > 7) return -1;
            return Story >= thresholds[chapter - 1] && Available(points[chapter - 1]) ? points[chapter - 1] : -1;
        }
        public HashSet<int> FreeNodes()
        {
            var result = new HashSet<int>();
            foreach (var node in Nodes) if (node.cost == 0) result.Add(node.id);
            return result;
        }
        public static string Music(float story) => "flowloop_" +
            (story < 3 ? 1 : story < 9 ? 2 : story < 15 ? 3 : story < 23 ? 4 : 5) + "_true";
    }
}
