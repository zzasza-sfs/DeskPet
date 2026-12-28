using System.Windows;
using System.Windows.Controls;

namespace DeskPet;

public partial class RoomWindow
{
    internal int CurrentFloorForTest => _layout.CurrentFloor;
    internal int UnlockedFloorsForTest => _layout.UnlockedFloors;
    internal void SwitchFloorForTest(int floor) => SwitchToFloor(floor, silent: true);

    private List<PlacedRoomItem> ActiveFloorItems => _layout.GetItemsOnFloor(_layout.CurrentFloor);

    private void OnSwitchFloorClick(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement el || el.Tag is not string tag || !int.TryParse(tag, out var targetFloor))
            return;

        if (targetFloor > _layout.UnlockedFloors)
        {
            _drawerTab = 3;
            DrawerPanel.Visibility = Visibility.Visible;
            RebuildDrawerUi();
            ShowRoomBubble($"还没扩建 {targetFloor}F 呢！在下方「主题/扩建/楼层」卡片即可建造最高三层小楼～", 3.8);
            return;
        }

        SwitchToFloor(targetFloor, silent: false);
    }

    internal void SwitchToFloor(int floor, bool silent = false)
    {
        var clamped = Math.Clamp(floor, 1, _layout.UnlockedFloors);
        if (_layout.CurrentFloor == clamped) return;

        CancelActiveActivity(closeArcade: true);
        _selectedUid = null;
        _layout.CurrentFloor = clamped;
        _layout.Save();

        _appliedBgKey = string.Empty;
        _petPath.Clear();
        _petRoomWalking = false;

        RebuildPlacedItemsCanvas();
        UpdateBackdropAndGlow();
        UpdateHeaderAndCozyUi();
        if (DrawerPanel.Visibility == Visibility.Visible) RebuildDrawerUi();

        if (!silent)
        {
            _owner.PlayRoomUiSfx("sfx_pet");
            var label = RoomCatalog.FloorTitles[clamped - 1];
            ShowRoomBubble($"来到 {clamped}F「{label}」啦！每层楼都可以独立换壁纸和摆放家具哦～", 3.0);
        }
    }

    private void UpdateFloorSwitcherButtonsUi()
    {
        if (Floor1Btn is null || Floor2Btn is null || Floor3Btn is null) return;
        ApplyFloorBtnStyle(Floor1Btn, 1);
        ApplyFloorBtnStyle(Floor2Btn, 2);
        ApplyFloorBtnStyle(Floor3Btn, 3);
    }

    private void ApplyFloorBtnStyle(Button btn, int floor)
    {
        var unlocked = floor <= _layout.UnlockedFloors;
        var active = _layout.CurrentFloor == floor;

        var suffix = string.Empty;
        if (unlocked && _owner.IsSleepingForTest && (_layout.FindPlaced("bed")?.Floor ?? 1) == floor)
            suffix = "💤";
        else if (unlocked && _owner.IsWorkingForTest && (_layout.FindPlaced("work_desk")?.Floor ?? 1) == floor)
            suffix = "💻";
        else if (!unlocked)
            suffix = "🔒";

        btn.Content = $"{floor}F{suffix}";
        btn.Background = active ? DecOnBg : (unlocked ? DecOffBg : MakeBrush("#EFE9DC"));
        btn.Foreground = active ? MakeBrush("#4A320C") : (unlocked ? MakeBrush("#5C4F38") : MakeBrush("#A89D86"));
        btn.ToolTip = unlocked
            ? $"切换到 {floor}F（{RoomCatalog.FloorTitles[floor - 1]}）"
            : $"尚未建造 {floor}F（需 {RoomCatalog.FloorBuildPrices[floor - 1]} 币，点击前往扩建）";
    }

    private void HandleStairsClick(bool goingDown = false)
    {
        if (_layout.UnlockedFloors <= 1)
        {
            _drawerTab = 3;
            DrawerPanel.Visibility = Visibility.Visible;
            RebuildDrawerUi();
            ShowRoomBubble("楼梯已就位！去下方「主题/扩建/楼层」花 260 币建造二楼，就能带我爬楼梯上楼玩啦～", 4.0);
            return;
        }
        if (goingDown)
        {
            var downFloor = Math.Max(1, _layout.CurrentFloor - 1);
            SwitchToFloor(downFloor, silent: false);
            return;
        }
        if (_layout.CurrentFloor >= _layout.UnlockedFloors)
        {
            var fallbackDown = Math.Max(1, _layout.CurrentFloor - 1);
            SwitchToFloor(fallbackDown, silent: false);
            return;
        }
        SwitchToFloor(_layout.CurrentFloor + 1, silent: false);
    }

    private void BuildExpansionAndFloorCards(double fullRowWidth)
    {
        var tier = RoomCatalog.GetTier(_layout.Tier);
        // Account for ScrollViewer vertical scrollbar (~18px) + card right margin (6px) so 2 cards sit cleanly side-by-side!
        var usableW = Math.Max(360.0, fullRowWidth - 22.0);
        var twoColWidth = Math.Floor((usableW - 14.0) / 2.0);
        var cardW = usableW >= 460 ? twoColWidth : usableW - 4.0;

        // Card 1: Horizontal Room Tier Expansion (Tier 1 -> 2 -> 3 -> 4!)
        var hasNextTier = _layout.Tier < RoomCatalog.Tiers.Length;
        var nextTier = hasNextTier ? RoomCatalog.GetTier(_layout.Tier + 1) : tier;
        var thumbRel = nextTier.Tier >= 4
            ? $"room/extra/room_bg_{_layout.GetEffectiveWallTheme(_layout.CurrentFloor)}_day_t4.png"
            : $"room/room_bg_{_layout.GetEffectiveWallTheme(_layout.CurrentFloor)}_day_t{nextTier.Tier}.png";

        var expCard = BuildDrawerCard(
            hasNextTier ? $"户型扩建：{nextTier.Name}" : $"户型已满级：{tier.Name}",
            hasNextTier ? $"从 {tier.Width}×{tier.Height} 扩至 {nextTier.Width}×{nextTier.Height}（单层上限 {nextTier.MaxItems} 件）" : tier.Description,
            LoadCachedAsset(thumbRel),
            !hasNextTier, hasNextTier,
            hasNextTier ? $"{nextTier.Price} 币扩建" : "已满级",
            () =>
            {
                if (_layout.TryExpandRoom(_owner.Stats, out var msg))
                {
                    _owner.Stats.Save();
                    _layout.Save();
                    _owner.PlayRoomUiSfx("sfx_buy");
                    ApplyTierSizeAndRebuild();
                    _owner.RefreshUiFromRoom();
                    ShowRoomBubble(msg, 4.5);
                }
                else ShowRoomBubble(msg, 3.6);
            }, wide: true);
        expCard.Width = cardW;
        DrawerItemsWrap.Children.Add(expCard);

        // Card 2: Vertical Multi-Floor Construction (1F -> 2F -> 3F, Max 3 Floors!)
        var hasNextFloor = _layout.UnlockedFloors < RoomCatalog.MaxFloors;
        var nextFloorNum = hasNextFloor ? _layout.UnlockedFloors + 1 : RoomCatalog.MaxFloors;
        var nextFloorPrice = hasNextFloor ? RoomCatalog.FloorBuildPrices[nextFloorNum - 1] : 0;

        var floorCard = BuildDrawerCard(
            hasNextFloor ? $"楼层建设：扩建 {nextFloorNum}F（{RoomCatalog.FloorTitles[nextFloorNum - 1]}）" : "楼层已满级：三层像素独栋小楼",
            hasNextFloor
                ? $"当前 {_layout.UnlockedFloors}/3 层 · 扩建后新增独立楼层空间，家具总上限 +24 件、温馨 +15"
                : $"已全部解锁 1F / 2F / 3F（总家具上限 {_layout.GetMaxTotalItems()} 件 · 点顶部楼层或楼梯切换）",
            LoadCachedAsset("room/extra/furn_stairs.png"),
            !hasNextFloor, hasNextFloor,
            hasNextFloor ? $"{nextFloorPrice} 币建{nextFloorNum}F" : "已三层满级",
            () =>
            {
                if (_layout.TryBuildNextFloor(_owner.Stats, out var msg))
                {
                    _owner.Stats.Save();
                    _layout.Save();
                    _owner.PlayRoomUiSfx("sfx_buy");
                    _appliedBgKey = string.Empty;
                    RebuildPlacedItemsCanvas();
                    UpdateBackdropAndGlow();
                    UpdateHeaderAndCozyUi();
                    RebuildDrawerUi();
                    _owner.RefreshUiFromRoom();
                    ShowRoomBubble(msg, 4.6);
                }
                else ShowRoomBubble(msg, 3.6);
            }, wide: true);
        floorCard.Width = cardW;
        DrawerItemsWrap.Children.Add(floorCard);
    }
}
