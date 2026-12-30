#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using GameHelper.RemoteEnums;
using GameOffsets.Natives;
using GameOffsets.Objects.UiElement;

namespace GameHelper.Detections;

public static partial class GameDetections
{
    private readonly record struct UiNode(nint Address, string Id, bool Visible, StdVector Children,
        StdTuple2D<float> UnscaledSize);

    public static HudFacts ReadHud() => ReadHud(inspectDevice: false);

    internal static HudFacts ReadHud(bool inspectDevice)
    {
        var ui = Core.States.InGameStateObject.GameUi;
        var panels = TryNode(ui.Address, 0, true, out var root) ? Children(root) : [];
        var hud = Children(Find(panels, "HUD"));
        var bar = Find(Find(hud, "HUDRight"), "skills_bar");
        var buttons = ReadButtons(bar);
        int? visibleSlots = buttons.Length == 8 ? buttons.Length : null;
        bool? keyboard = !Core.GHSettings.EnableControllerMode && visibleSlots == 8 && ValidUi(ui.MiniMap.Address)
            ? true : null;
        bool? chat = ValidUi(ui.ChatParent.Address) ? ui.ChatParent.IsChatActive : null;
        bool? modal = Visibility(panels, "modal_dialog_overlay");
        var otherDialog = panels.Any(p => p.Visible && p.Id is "instance_chooser_window" or
            "waiting_for_trade_window" or "atlas_pass_reward_received_modal" or "async_trade_price_item_dialog");
        var augury = Find(panels, "augury_card_selection_window");
        if (ui.AuguryWindowVisible || augury.Visible || otherDialog)
            modal = true;
        var editor = panels.Any(p => p.Visible && p.Id is "tab_editor" or "item_note_editor" or "unstack_window" or
            "atlas_tree_editor" or "NumericValueEditor");

        var (inventoryOpen, inventoryGrid) = ReadBackpack(panels);
        var (stashOpen, atlas, personal) = ReadWindows(panels);
        bool? atlasOpen = atlas.Address == 0 ? null : atlas.Visible;
        var visibleWindows = panels.Count(p => p.Visible && p.Id.Length == 0 &&
            Children(p).Any(child => child.Id is "client_area" or "close_button" or "textField"));
        var inventoryOnly = inventoryOpen == true && inventoryGrid != null && visibleWindows == 1;
        var worldOnly = inventoryOpen == false && visibleWindows == 0;
        var cursor = ReadContainer(InventoryName.Cursor1);
        UiBounds? confirmFates = null;
        var closeFates = augury.Visible && !editor && !otherDialog && keyboard == true && chat == false &&
                worldOnly && stashOpen == false && atlasOpen == false && cursor?.Items.Length == 0 &&
                ValidUi(ui.LargeMap.Address) && !ui.LargeMap.IsVisible && Visibility(panels, "death_screen") == false
                ? ReadInvokeFatesClose(root, panels, augury, out confirmFates) : null;
        var device = ReadDevice(atlas, atlasOpen, inspectDevice);
        var selectedDevice = inventoryOpen == true && inventoryGrid != null && atlasOpen == true &&
            device is { Visible:true, SelectedNode:"MapWorldsJungleValley", SelectedCanvasIndex:not null,
                MapSlot:not null, Activate:not null, Search:not null } &&
            device.DeviceCount != null && keyboard == true && chat == false && modal == false &&
            !editor && stashOpen == false && cursor?.Items.Length == 0 &&
            Visibility(panels, "death_screen") == false &&
            !panels.Any(p => p.Visible && p.Id is "changing_area_message" or "waiting_banner" or
                "spectating_banner" or "tutorial_panel");
        return new(keyboard, chat, inventoryOpen, modal, Visibility(panels, "death_screen"),
            ValidUi(ui.LargeMap.Address) ? ui.LargeMap.IsVisible : null,
            cursor == null ? null : cursor.Items.Length > 0, null, ReadMapCompletion(),
            stashOpen == true && personal.Visible && inventoryOpen == true && !editor && !otherDialog &&
                atlasOpen == false && modal == false ? ReadPersonalStash(personal) : new(stashOpen,null,null,null),
            device)
        {
            DeviceMouseOnly = selectedDevice,
            InvokeFatesClose = closeFates,
            InvokeFatesConfirm = confirmFates,
            KeyboardCaptured = editor || chat == true ? true :
                keyboard == true && chat == false && modal == false && stashOpen == false &&
                atlasOpen == false && (worldOnly || inventoryOnly) && Visibility(panels, "death_screen") == false &&
                !panels.Any(p => p.Visible && p.Id is "changing_area_message" or "waiting_banner" or
                    "spectating_banner" or "tutorial_panel") ? false : null,
            HoveredLabel = worldOnly && atlasOpen == false && stashOpen == false && modal == false &&
                chat == false && keyboard == true && cursor?.Items.Length == 0 &&
                ValidUi(ui.LargeMap.Address) && !ui.LargeMap.IsVisible ? ReadLabelHover() : null,
            Resources = ReadResources(hud, bar),
            VisibleSkillSlots = visibleSlots,
            SkillButtons = buttons,
            InventoryGrid = inventoryGrid,
        };
    }

    private static UiBounds? ReadInvokeFatesClose(UiNode root, UiNode[] panels, UiNode popup, out UiBounds? confirm)
    {
        confirm = null;
        // The client sometimes appends one empty zero-size leaf after the modal.
        // Keep it in both full snapshots so a changing overlay still vetoes input.
        int last=panels.Length-1;
        if (last>=2 && panels[last]!=popup && panels[last] is { Visible:true } tail &&
            EmptyFatesTail(tail.Id,tail.UnscaledSize.X,tail.UnscaledSize.Y,tail.Children.TotalElements(8)))
            last--;
        // Require the modal backdrop and its foreground window, in that order. The
        // small control beside Invoke is inside the body, not the direct close child.
        if (Core.States.InGameStateObject.CurrentWorldInstance.AreaDetails.Id != "MapWorldsJungleValley" ||
            last < 1 || panels[last] != popup || panels[last-1].Id != "modal_dialog_overlay" ||
            Visibility(panels, "modal_dialog_overlay") != true || panels[last-1].Children.TotalElements(8) != 0 ||
            panels.Any(p => p.Visible && p.Id is not ("" or "map_overlay" or "top_icons_layout" or "HUD" or
                "PopupManager" or "pvp_notification_manager" or "notification_display" or "full_description_fixture" or
                "modal_dialog_overlay" or "augury_card_selection_window")) ||
            Find(panels, "PopupManager").Children.TotalElements(8) != 0 ||
            Children(popup) is not [{ Visible:false }, { Visible:false }, { Visible:true } body, { Visible:true } close] parts ||
            Children(body) is not { Length:12 } controls || controls[3] is not { Visible:true } title ||
            close.Children.TotalElements(8) != 0 || title.Children.TotalElements(8) != 0 ||
            close.UnscaledSize.X != 41 || close.UnscaledSize.Y != 41 ||
            title.UnscaledSize.X != 450 || title.UnscaledSize.Y != 46 ||
            ReadLabelText(title) != "Invoke Fates" || Bounds(title) is not { } caption ||
            Bounds(close) is not { } box || Bounds(panels[last-1]) is not { } screen)
            return null;

        var scale = box.Width / 41;
        if (scale <= 0 || Math.Abs(box.Width - box.Height) > 1 || Math.Abs(caption.Width - 450 * scale) > 1 ||
            Math.Abs(CenterX(box) - CenterX(caption) - 724.5f * scale) > 2 ||
            Math.Abs(box.Y - caption.Y - 4 * scale) > 2 ||
            box.X < screen.X || box.Y < screen.Y || box.X + box.Width > screen.X + screen.Width ||
            box.Y + box.Height > screen.Y + screen.Height ||
            !SameChildren(root, panels) || !SameChildren(popup, parts) || !SameChildren(body, controls) ||
            ReadLabelText(title) != "Invoke Fates" || Bounds(close) != box || Bounds(title) != caption)
            return null;
        // Match a real child of this dialog. The adjacent checkbox and the X
        // are separate controls and must never serve as click targets.
        var candidates = new List<UiNode>();
        foreach (var control in controls.Where(c => c.Visible))
        {
            if (control.UnscaledSize.X >= 190 && control.UnscaledSize.Y >= 38 &&
                Bounds(control) is { } direct && ConfirmGeometry(box, direct))
                candidates.Add(control);
            if (control.Children.TotalElements(8) is < 1 or > 16) continue;
            foreach (var nested in Children(control))
                if (nested.Visible && nested.UnscaledSize.X >= 190 && nested.UnscaledSize.Y >= 38 &&
                    Bounds(nested) is { } child && ConfirmGeometry(box, child)) candidates.Add(nested);
        }
        if (candidates is [var button] && Bounds(button) is { } target && ConfirmGeometry(box,target) &&
            SameChildren(body, controls) && SameChildren(popup, parts) && SameChildren(root, panels) &&
            ReadLabelText(title) == "Invoke Fates" && Bounds(close) == box && Bounds(button) == target)
            confirm = target;
        return box;
    }

    internal static bool EmptyFatesTail(string id, float width, float height, long children) =>
        id=="" && width==0 && height==0 && children==0;

    internal static bool ConfirmGeometry(UiBounds close, UiBounds candidate)
    {
        float scale = close.Width / 41f;
        return scale > 0 && Math.Abs(close.Height - close.Width) <= 1 &&
            candidate.Width / scale is >= 190 and <= 233 && candidate.Height / scale is >= 38 and <= 62 &&
            Math.Abs((CenterX(close) - CenterX(candidate)) / scale - 724.5f) <= 3 &&
            Math.Abs((candidate.Y + candidate.Height / 2 - close.Y - close.Height / 2) / scale - 613f) <= 6;
    }

    private static UiBounds[] ReadButtons(UiNode bar)
    {
        if (!bar.Visible || Children(bar) is not { Length: 14 } parts)
            return [];
        var buttons = new List<UiBounds>(8);
        foreach (var child in parts)
        {
            if (!child.Visible || child.Children.TotalElements(8) != 3)
                continue;
            if (Bounds(child) is not { } box || Math.Abs(box.Width - box.Height) > 1)
                return [];
            buttons.Add(box);
        }
        if (buttons.Count != 8)
            return [];

        var sorted = buttons.OrderBy(b => b.Y).ToArray();
        if (sorted[2].Y - sorted[0].Y > 1 || sorted[7].Y - sorted[3].Y > 1 ||
            sorted[3].Y < sorted[2].Y + sorted[2].Height)
            return [];
        var rows = sorted.Take(3).OrderBy(b => b.X).Concat(sorted.Skip(3).OrderBy(b => b.X)).ToArray();
        for (var i = 1; i < rows.Length; i++)
            if (i != 3 && rows[i].X < rows[i - 1].X + rows[i - 1].Width - 1)
                return [];
        return rows;
    }

    private static (bool? Open, UiBounds? Bounds) ReadBackpack(UiNode[] panels)
    {
        UiNode window = default;
        UiNode grid = default;
        foreach (var panel in panels)
        {
            if (panel.Id.Length != 0 || panel.Children.TotalElements(8) != 7)
                continue;
            var parts = Children(panel);
            if (parts.Length != 7 || parts[0].Id != "close_button" || parts[1].Id != "label_title" ||
                parts[2].Id != "client_area" || parts[2].Children.TotalElements(8) != 0 ||
                parts[4].Children.TotalElements(8) != 1 ||
                parts[5].Children.TotalElements(8) != 1 || parts[6].Children.TotalElements(8) != 38)
                continue;

            var equipment = Children(parts[3]);
            var index = BackpackGridIndex(parts[3].Children.TotalElements(8),
                equipment.Select(node => node.UnscaledSize).ToArray());
            if (window.Address != 0 || index < 0)
                return (null, null);
            window = panel;
            grid = equipment[index];
        }

        if (window.Address == 0)
            return (null, null);
        if (!window.Visible)
            return (false, null);
        if (Bounds(grid) is not { } box || Math.Abs(box.Width / 12 - box.Height / 5) > 0.5f)
            return (true, null);
        return (true, box);
    }

    private static int BackpackGridIndex(long declaredCount, StdTuple2D<float>[] sizes)
    {
        // A hideout -> map transition grew the equipment list from 39 to 41.
        // Extra controls appear in pairs before the fixed tail. The backpack
        // remains fourth from the end even when the entire panel is hidden.
        if (declaredCount is < 31 or > 512 || declaredCount % 2 == 0 || sizes.Length != declaredCount)
            return -1;
        if (declaredCount > 33 && (sizes[^5].X != 390 || sizes[^5].Y != 156 ||
            sizes[^3].X != 312 || sizes[^3].Y != 390))
            return -1;

        // Preserve the previously verified layouts. Recognize additional lengths
        // only with the measured run of 56x112 controls and matching tail anchors.
        if (declaredCount is not (31 or 33 or 37 or 39))
        {
            for (int i = 6; i < sizes.Length - 23; i++)
                if (sizes[i].X != 56 || sizes[i].Y != 112)
                    return -1;
            if (sizes[^23] is not { X: 71, Y: 38 } || sizes[^22] is not { X: 71, Y: 38 } ||
                sizes[^21] is not { X: 1, Y: 1 } || sizes[^20] is not { X: 1, Y: 1 } ||
                sizes[^2] is not { X: 56, Y: 112 } || sizes[^1] is not { X: 56, Y: 112 })
                return -1;
        }

        var index = -1;
        for (var i = 0; i < sizes.Length; i++)
        {
            if (sizes[i].X != 12 * 78 || sizes[i].Y != 5 * 78)
                continue;
            if (index >= 0 || i != sizes.Length - 4)
                return -1;
            index = i;
        }
        return index;
    }

    private static UiBounds? Bounds(UiNode node)
    {
        if (!node.Visible || node.Children.TotalElements(8) is < 0 or > 512 || !ValidUi(node.Address))
            return null;
        var element = Core.States.InGameStateObject.GameUi.Element(node.Address);
        var position = element.Postion;
        var size = element.Size;
        if (!element.IsVisible || !float.IsFinite(position.X) || !float.IsFinite(position.Y) ||
            !float.IsFinite(size.X) || !float.IsFinite(size.Y) || size.X <= 0 || size.Y <= 0)
            return null;
        return new(position.X, position.Y, size.X, size.Y);
    }

    private static DeviceFacts ReadDevice(UiNode atlas, bool? atlasOpen, bool inspectDevice)
    {
        var (storageGrid, search) = ReadAtlas(atlas);
        var device = new DeviceFacts(atlasOpen == false ? false : null, atlasOpen, null, null, ReadMapStorage(),
            null, null) { StorageGrid = storageGrid, Search = search };
        if (!atlas.Visible || Children(atlas) is not { Length: 8 } panels)
            return device;
        if (!panels[7].Visible)
            return device with { Visible = false };
        if (Children(panels[7]) is not { Length: 1 } overlay ||
            Children(overlay[0]) is not { Length: 11 } window ||
            Children(window[1]) is not { Length: 2 } header ||
            Children(header[0]) is not { Length: 1 } title ||
            Children(window[2]) is not { Length: 6 } slots ||
            window[3].Children.TotalElements(8) != 2 || Bounds(window[3]) is not { } activate ||
            Bounds(slots[0]) is not { } slot || Bounds(title[0]) is not { } text ||
            Math.Abs(slot.Width - slot.Height) > 1 || Math.Abs(CenterX(slot) - CenterX(activate)) > 2 ||
            Math.Abs(CenterX(text) - CenterX(activate)) > 2 || text.Y >= slot.Y || slot.Y >= activate.Y)
            return device;

        device = device with
        {
            Visible = true,
            TitleBounds = text,
            MapSlot = slot,
            Sample = inspectDevice ? SampleDevice(window, slots, title[0]) : null,
            Activate = new(activate.X, activate.Y, activate.Width, activate.Height, true, null),
        };

        // A selected node sits directly below the popup. This index belongs to the current
        // canvas only. It is not a map ID and must never be treated as a persistent identifier.
        if (Bounds(overlay[0]) is not { } popup)
            return device;
        var nodes = Children(panels[0]);
        if (nodes.Length != panels[0].Children.TotalElements(8))
            return device;
        int? selected = null;
        UiBounds? selectedBounds = null;
        for (var i = 0; i < nodes.Length; i++)
        {
            if (nodes[i].Children.TotalElements(8) != 0 || Bounds(nodes[i]) is not { } bounds ||
                bounds.Width > slot.Width || Math.Abs(bounds.Width - bounds.Height) > 1 ||
                Math.Abs(CenterX(slot) - CenterX(bounds)) > 2 ||
                Math.Abs(bounds.Y + bounds.Height / 2 - (popup.Y + popup.Height + slot.Height / 2)) > 3)
                continue;
            if (selected.HasValue)
                return device;
            selected = i;
            selectedBounds = bounds;
        }
        device = device with { SelectedCanvasIndex = selected, SelectedNodeBounds = selectedBounds };
        if (selected is not { } index || selectedBounds == null ||
            !Core.States.InGameStateObject.CurrentWorldInstance.AreaDetails.IsHideout ||
            Core.GHSettings.EnableControllerMode)
            return device;

        // Only a stable, known caption identifies the destination. The selected index changes
        // with the canvas and is useful only to recheck the same visual node in this read.
        var caption = ReadLabelText(title[0]);
        if (AtlasDestination(caption) is not { } destination ||
            !SameChildren(atlas, panels) || !SameChildren(panels[7], overlay) ||
            !SameChildren(overlay[0], window) || !SameChildren(window[1], header) ||
            !SameChildren(header[0], title) || !SameChildren(window[2], slots) ||
            !TryNode(nodes[index].Address, panels[0].Address, true, out var current) ||
            current != nodes[index] || Bounds(current) != selectedBounds ||
            Bounds(title[0]) != text || Bounds(slots[0]) != slot || Bounds(window[3]) != activate ||
            ReadLabelText(title[0]) != caption)
            return device;
        device = device with { SelectedNode = destination, Title = caption };
        if (destination != "MapWorldsJungleValley" || !TryReadJungleDevice(out var map) ||
            !slots[0].Visible || slots.Skip(1).Any(s => s.Visible || s.Children.TotalElements(8) != 1) ||
            Children(slots[0]) is not { } contents || contents.Length != slots[0].Children.TotalElements(8) ||
            contents.Any(c => !c.Visible) || Children(window[3]) is not [{ Visible:true }, var disabled] layers ||
            !Core.Process.Handle.TryReadMemory(window[3].Address, out UiElementBaseOffset button) ||
            button.Self != window[3].Address ||
            JungleButtonState(map!=null,contents.Length,button.Flags,disabled.Visible) is not { } enabled ||
            !SameChildren(window[3],layers) || !SameChildren(slots[0],contents) ||
            !SameChildren(window[2],slots) || !SameChildren(overlay[0],window) ||
            Bounds(window[3]) != activate || ReadLabelText(title[0]) != caption)
            return device;
        return device with { Map=map, DeviceCount=map==null ? 0 : 1, CanActivate=enabled };
    }

    // Observed with an empty slot and after inserting a normal tier-2 key.
    // The disabled overlay disappears and bit 13 comes on for the usable button.
    internal static bool? JungleButtonState(bool hasMap, int children, uint flags, bool disabled)
    {
        if ((flags & 0x800) == 0 || disabled == hasMap || ((flags & 0x2000) != 0) != hasMap ||
            children != (hasMap ? 2 : 1)) return null;
        return hasMap;
    }

    internal static string? AtlasDestination(string? caption) =>
        caption is "Jungle Valley" or "Jungle Valley Map" ? "MapWorldsJungleValley" : null;

    private static bool SameChildren(UiNode node, UiNode[] snapshot)
    {
        if (!TryNode(node.Address, 0, true, out var fresh) || !fresh.Visible || fresh != node ||
            fresh.Children.TotalElements(8) != snapshot.Length)
            return false;
        return Children(fresh).SequenceEqual(snapshot);
    }

    private static DeviceSample? SampleDevice(UiNode[] window, UiNode[] slots, UiNode title)
    {
        if (window[2].Children.TotalElements(8) != slots.Length || slots.Length != 6 ||
            slots.Select(s => s.Address).Distinct().Count() != slots.Length)
            return null;

        var counts = new (int Total, int Visible)[slots.Length];
        for (int i = 0; i < slots.Length; i++)
        {
            var children = Children(slots[i]);
            if (slots[i].Children.TotalElements(8) != children.Length ||
                children.Select(c => c.Address).Distinct().Count() != children.Length)
                return null;
            counts[i] = (children.Length, children.Count(c => c.Visible));
        }

        // Compare only expected English captions. Do not retain arbitrary UI strings.
        var text = ReadLabelText(title);
        var map1 = ReadContainer(InventoryName.Map1);
        uint? flags = Core.Process.Handle.TryReadMemory(window[3].Address, out UiElementBaseOffset button) &&
            button.Self == window[3].Address ? (uint)button.Flags : null;
        if (!TryNode(window[2].Address, 0, true, out var group) || !group.Visible ||
            group.Children.TotalElements(8) != slots.Length || !Children(group).SequenceEqual(slots))
            return null;
        return new(map1, counts, text is "Jungle Valley" or "Dunes" or "Jungle Valley Map" or "Dunes Map" &&
            text == ReadLabelText(title) ? text : null, flags);
    }

    private static float CenterX(UiBounds bounds) => bounds.X + bounds.Width / 2;

    private static (UiBounds? Grid, UiBounds? Search) ReadAtlas(UiNode atlas)
    {
        if (!atlas.Visible || Children(atlas) is not { Length: 8 } panels)
            return default;
        var storage = Children(panels[3]);
        var search = Children(panels[5]);
        var tray = storage.Length == 1 ? Children(storage[0]) : [];
        var searchPanel = search.Length == 1 ? Children(search[0]) : [];
        var box = tray.Length == 3 ? Bounds(tray[1]) : null;
        if (box is null || Math.Abs(box.Width / 4 - box.Height / 5) > 0.5f)
            box = null;
        return (box, searchPanel.Length == 3 ? Bounds(searchPanel[2]) : null);
    }

    internal static int? ActiveStashPage(string? title, long expected, bool[] visible)
    {
        if (title!="Stash" || expected!=visible.Length || expected is <1 or >512) return null;
        int index=Array.IndexOf(visible,true);
        return index>=0 && Array.LastIndexOf(visible,true)==index ? index : null;
    }

    // Reading a personal tab does not prove that the search field has released
    // keyboard focus or that Ctrl-click would override stash affinities.
    private static StashFacts ReadPersonalStash(UiNode panel)
    {
        StashFacts unknown=new(true,null,null,null);
        var title=Find(panel,"label_title");
        var control=Find(Find(panel,"client_area"),"stash_control");
        if (!title.Visible || !control.Visible || Children(control) is not [{ Visible:true } group])
            return unknown;
        var pages=Find(Find(group,"top_level_tabs"),"pages_container");
        if (!pages.Visible) return unknown;
        var tabs=Children(pages);
        if (ActiveStashPage(ReadLabelText(title),pages.Children.TotalElements(8),
                tabs.Select(t=>t.Visible).ToArray()) is not { } index ||
            tabs.DistinctBy(t=>t.Address).Count()!=tabs.Length) return unknown;
        var active=tabs[index];
        InventoryFacts? contents=null;
        if (active.Children.TotalElements(8)==1 && Children(active) is [{ Visible:true } wrapper] &&
            wrapper.Children.TotalElements(8)==1 && Children(wrapper) is [{ Visible:true } grid] &&
            grid.UnscaledSize.X==936 && grid.UnscaledSize.Y==936)
        {
            var icons=Children(grid);
            var inventory=ReadStashGrid(grid.Address);
            if (inventory!=null && icons.Length==inventory.Items.Length+1 &&
                icons[0] is { Visible:true, UnscaledSize.X:512, UnscaledSize.Y:512 } &&
                icons.All(i=>i.Visible) &&
                inventory.Items.Select(i=>(i.Width*78f,i.Height*78f)).Order()
                    .SequenceEqual(icons.Skip(1).Select(i=>(i.UnscaledSize.X,i.UnscaledSize.Y)).Order()) &&
                SameChildren(grid,icons) && SameChildren(wrapper,[grid]) && SameChildren(active,[wrapper]))
                contents=inventory;
        }
        return SameChildren(pages,tabs) && SameChildren(control,[group]) && ReadLabelText(title)=="Stash"
            ? new(true,index,tabs.Length,contents) : unknown;
    }

    private static (bool? Stash, UiNode Atlas, UiNode Personal) ReadWindows(UiNode[] panels)
    {
        var stash = new List<UiNode>(2);
        var atlas = new List<UiNode>(1);
        foreach (var panel in panels)
        {
            if (panel.Id != string.Empty)
                continue;
            // Anonymous sibling order can change between areas. Use these observed sizes only
            // to bound the number of child reads. Identity requires the named descendant.
            var count = panel.Children.TotalElements(8);
            if (count is 6 or 7)
            {
                if (Find(Find(panel, "client_area"), "stash_control").Address != 0)
                    stash.Add(panel);
            }
            else if (count == 8)
            {
                foreach (var child in Children(panel).Where(node => node.Children.TotalElements(8) == 1))
                foreach (var group in Children(child).Where(node => node.Children.TotalElements(8) == 3))
                {
                    if (Find(group, "voidstone_storage_frame").Address != 0)
                        atlas.Add(panel);
                }
            }
        }

        // Two separate windows have a stash_control. Neither identifies a personal transfer target.
        var open=stash.Where(p=>p.Visible).ToArray();
        return (stash.Count==2 ? open.Length>0 : null, atlas.Count==1 ? atlas[0] : default,
            stash.Count==2 && open is [var window] ? window : default);
    }

    private static bool ValidUi(nint address) => address > 0 &&
        Core.Process.Handle.TryReadMemory(address, out UiElementBaseOffset element) && element.Self == address;

    private static bool TryNode(nint address, nint parent, bool visible, out UiNode child)
    {
        child = default;
        var reader = Core.Process.Handle;
        if (address <= 0 || !reader.TryReadMemory(address, out UiElementBaseOffset element) ||
            element.Self != address || (parent != 0 && element.ParentPtr != parent))
            return false;
        child = new(address, reader.ReadStdWString(element.StringIdPtr),
            visible && UiElementBaseFuncs.IsVisibleChecker(element.Flags), element.ChildrensPtr, element.UnscaledSize);
        return true;
    }

    private static UiNode[] Children(UiNode parent)
    {
        if (parent.Address == 0 || !TryVector(parent.Children, 512, out nint[] addresses))
            return [];
        var result = new List<UiNode>(addresses.Length);
        foreach (var address in addresses)
        {
            if (TryNode(address, parent.Address, parent.Visible, out var child))
                result.Add(child);
        }
        return result.ToArray();
    }

    private static bool? Visibility(UiNode[] panels, string id)
    {
        var node = Find(panels, id);
        return node.Address == 0 ? null : node.Visible;
    }

    private static UiNode Find(UiNode parent, string id) => Find(Children(parent), id);

    private static UiNode Find(UiNode[] children, string id)
    {
        var found = default(UiNode);
        foreach (var child in children)
        {
            if (child.Id != id)
                continue;
            if (found.Address != 0)
                return default;
            found = child;
        }
        return found;
    }
}
