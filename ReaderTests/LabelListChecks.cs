using static GameHelper.RemoteObjects.States.InGameStateObjects.ImportantUiElements;
using Node = GameOffsets.Natives.StdListNode<GameOffsets.Objects.UiElement.LabelOnGroundStruct>;

internal static class LabelListChecks
{
    internal static void Run()
    {
        var labels = new Dictionary<nint, nint>();
        var nodes = new Dictionary<nint, Node>();
        LabelListHeader Build(params (int Entity, int Label)[] pairs)
        {
            nodes.Clear();
            for (var i = 0; i < pairs.Length; i++)
            {
                nodes[10 + i] = new Node
                {
                    Previous = i == 0 ? 2 : 9 + i,
                    Next = i + 1 == pairs.Length ? 2 : 11 + i,
                    Data = new() { Entity = pairs[i].Entity, Label = pairs[i].Label },
                };
            }
            return new(1, 2, pairs.Length, pairs.Length == 0 ? 2 : 10, pairs.Length == 0 ? 2 : 9 + pairs.Length);
        }

        bool Read(LabelListHeader? before, LabelListHeader? after)
        {
            labels[999] = 888; // previous frame
            int headers = 0;
            LabelListHeader? Header()
            {
                Require(labels.Count == 0, "A partial or previous mapping was visible during validation.");
                return ++headers == 1 ? before : after;
            }

            var valid = TryReadLabelList(labels, Header, ptr => nodes.TryGetValue(ptr, out var node) ? node : null);
            Require(!labels.ContainsKey(999) && (valid ? headers == 2 : labels.Count == 0),
                "A failed traversal retained labels or failed to recheck the header.");
            return valid;
        }

        var empty = Build();
        Require(Read(empty, empty) && labels.Count == 0, "Empty sentinel list rejected.");
        var h = Build((100, 200), (101, 201));
        Require(Read(h, h) && labels.Count == 2 && labels[100] == 200 && labels[101] == 201,
            "Stable entity and label pairs lost.");
        foreach (var changed in new LabelListHeader?[]
        {
            null, h with { Root = 3 }, h with { Head = 3 }, h with { Count = 3 },
            h with { First = 11 }, h with { Last = 10 },
        })
            Require(!Read(h, changed), "Changed header accepted.");

        foreach (var bad in new LabelListHeader?[]
        {
            null, h with { Root = 0 }, h with { Head = 0 }, h with { Count = -1 },
            h with { Count = 20_001 }, h with { Count = 1 }, h with { Count = 3 },
            h with { First = 0 }, h with { First = 2 }, h with { Last = 10 },
        })
            Require(!Read(bad, bad), "Invalid bounds or inconsistent sentinel accepted.");

        nodes.Remove(11);
        Require(!Read(h, h), "Unreadable last node published a prefix.");
        h = Build((100, 200), (101, 201));
        var last = nodes[11];
        nodes[11] = last with { Previous = 2 };
        Require(!Read(h, h), "Broken back-link accepted.");
        nodes[11] = last with { Next = 0 };
        Require(!Read(h, h), "Unterminated list accepted.");
        nodes[11] = last with { Next = 10 };
        var cycle = h with { Count = 3 };
        Require(!Read(cycle, cycle), "Repeated node accepted.");

        h = Build((100, 200), (100, 201), (101, 202), (102, 202), (103, 203), (103, 203),
            (104, 0), (104, 204), (105, 205), (0, 205), (0, 0), (106, 206));
        Require(Read(h, h) && labels.Count == 1 && labels[106] == 206,
            "Ambiguous pairs leaked or unrelated valid labels were discarded.");
    }

    private static void Require(bool condition, string message)
    {
        if (!condition)
            throw new InvalidOperationException(message);
    }
}
