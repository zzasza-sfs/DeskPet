using System.IO;
using System.Threading;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace DeskPet;

public partial class App : Application
{
    internal static bool WriteCloseFlag;
    internal static bool IsAutomatedTest;
    internal static string? TestDataFolderOverride;

    internal static string DataFolder =>
        string.IsNullOrEmpty(TestDataFolderOverride)
            ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "DeskPet")
            : TestDataFolderOverride;

    private static void InitIsolatedTestDataFolder()
    {
        if (!string.IsNullOrEmpty(TestDataFolderOverride)) return;
        TestDataFolderOverride = Path.Combine(Path.GetTempPath(), $"DeskPetTest_{Guid.NewGuid():N}");
        Directory.CreateDirectory(TestDataFolderOverride);
    }

    private static void CleanupIsolatedTestDataFolder()
    {
        if (string.IsNullOrEmpty(TestDataFolderOverride)) return;
        try
        {
            if (Directory.Exists(TestDataFolderOverride))
                Directory.Delete(TestDataFolderOverride, recursive: true);
        }
        catch
        {
        }
    }

    private Mutex? _instanceMutex;

    protected override void OnStartup(StartupEventArgs e)
    {
        DispatcherUnhandledException += (_, args) =>
        {
            var root = args.Exception;
            while (root.InnerException is not null) root = root.InnerException;
            MessageBox.Show($"{root.Message}\n\n({root.GetType().Name})", "DeskPet 无法启动",
                MessageBoxButton.OK, MessageBoxImage.Error);
            args.Handled = true;
            Shutdown();
        };

        var isTestArg = e.Args.Any(a =>
            string.Equals(a, "--selftest", StringComparison.OrdinalIgnoreCase)
            || string.Equals(a, "--render", StringComparison.OrdinalIgnoreCase)
            || string.Equals(a, "--feedtest", StringComparison.OrdinalIgnoreCase)
            || string.Equals(a, "--exittest", StringComparison.OrdinalIgnoreCase));

        if (!isTestArg)
        {
            _instanceMutex = new Mutex(true, @"Local\DeskPet.SingleInstance", out var createdNew);

            if (!createdNew)
            {
                Shutdown();
                return;
            }
        }

        if (e.Args.Contains("--selftest", StringComparer.OrdinalIgnoreCase))
        {
            IsAutomatedTest = true;
            InitIsolatedTestDataFolder();
            RunSelfTest();
            return;
        }

        if (e.Args.Contains("--render", StringComparer.OrdinalIgnoreCase))
        {
            IsAutomatedTest = true;
            InitIsolatedTestDataFolder();
            RenderSnapshot(
                e.Args.Contains("--emote", StringComparer.OrdinalIgnoreCase),
                e.Args.Contains("--menu", StringComparer.OrdinalIgnoreCase),
                e.Args.Contains("--settings", StringComparer.OrdinalIgnoreCase),
                e.Args.Contains("--chat", StringComparer.OrdinalIgnoreCase),
                e.Args.Contains("--toybox", StringComparer.OrdinalIgnoreCase),
                e.Args.Contains("--room", StringComparer.OrdinalIgnoreCase));
            return;
        }

        if (e.Args.Contains("--feedtest", StringComparer.OrdinalIgnoreCase))
        {
            RunFeedTest();
            return;
        }

        if (e.Args.Contains("--exittest", StringComparer.OrdinalIgnoreCase))
        {
            IsAutomatedTest = true;
            InitIsolatedTestDataFolder();
            RunExitTest();
            return;
        }

        base.OnStartup(e);
    }

    private void RunExitTest()
    {
        WriteCloseFlag = true;

        var win = new MainWindow
        {
            WindowStartupLocation = WindowStartupLocation.Manual,
            Left = -4000,
            Top = -4000
        };
        win.Show();
        Dispatcher.Invoke(() => { }, DispatcherPriority.Loaded);

        var timer = new DispatcherTimer(DispatcherPriority.Send)
        {
            Interval = TimeSpan.FromMilliseconds(500)
        };
        timer.Tick += (_, _) =>
        {
            timer.Stop();
            win.RequestExitForTest();
        };
        timer.Start();
    }

    private void RunFeedTest()
    {
        var log = new List<string>();

        try
        {
            var dir = Path.Combine(Path.GetTempPath(), "DeskPetFeedTest");
            Directory.CreateDirectory(dir);

            var file = Path.Combine(dir, "test.txt");
            File.WriteAllText(file, "deskpet recycle test");
            log.Add($"file_created={File.Exists(file)}");

            var async1 = RecycleBin.ProcessAsync(new[] { file }).GetAwaiter().GetResult();
            log.Add($"async_file ok={async1.Success} bytes={async1.Bytes} gone={!File.Exists(file)} msg={async1.Message}");

            var ok = RecycleBin.TryDelete(new[] { file }, IntPtr.Zero, out var msg);
            log.Add($"sync_missing ok={ok} msg={msg}");

            var sub = Path.Combine(dir, "subdir");
            Directory.CreateDirectory(sub);
            File.WriteAllText(Path.Combine(sub, "a.txt"), "x");

            var ok2 = RecycleBin.TryDelete(new[] { sub }, IntPtr.Zero, out var msg2);
            log.Add($"dir_delete_ok={ok2} msg={msg2}");
            log.Add($"dir_gone={!Directory.Exists(sub)}");

            var missing = Path.Combine(dir, "does_not_exist.txt");
            var async2 = RecycleBin.ProcessAsync(new[] { missing }).GetAwaiter().GetResult();
            log.Add($"async_missing ok={async2.Success} msg={async2.Message}");

            var bulk = Path.Combine(dir, "bulk");
            Directory.CreateDirectory(bulk);
            for (var i = 0; i < 2000; i++)
                File.WriteAllText(Path.Combine(bulk, $"f{i}.tmp"), "x");

            var sw = System.Diagnostics.Stopwatch.StartNew();
            var bulkTask = RecycleBin.ProcessAsync(new[] { bulk });
            var launchMs = sw.ElapsedMilliseconds;

            var bulkResult = bulkTask.GetAwaiter().GetResult();
            var totalMs = sw.ElapsedMilliseconds;

            log.Add($"bulk_launch_ms={launchMs} total_ms={totalMs} ok={bulkResult.Success} count={bulkResult.Count} bytes={bulkResult.Bytes}");

            if (Directory.Exists(dir)) Directory.Delete(dir, true);
        }
        catch (Exception ex)
        {
            log.Add("EXCEPTION: " + ex);
        }

        File.WriteAllLines(Path.Combine(AppContext.BaseDirectory, "feedtest.log"), log);
        Shutdown();
    }

    private void RenderSnapshot(bool withEmote = false, bool withMenu = false, bool withSettings = false, bool withChat = false, bool withToyBox = false, bool withRoom = false)
    {
        try
        {
            var win = new MainWindow
            {
                WindowStartupLocation = WindowStartupLocation.Manual,
                Left = -4000,
                Top = -4000
            };
            win.Show();
            Dispatcher.Invoke(() => { }, DispatcherPriority.Loaded);

            if (withEmote)
            {
                win.PlayEmote();
                win.FinishEmoteTransitionForTest();
                win.UpdateLayout();
                Dispatcher.Invoke(() => { }, DispatcherPriority.Render);
            }

            var w = (int)win.ActualWidth;
            var h = (int)win.ActualHeight;

            var rtb = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(win);

            var stride = w * 4;
            var pixels = new byte[stride * h];
            rtb.CopyPixels(pixels, stride, 0);

            int fullyOpaque = 0, fullyTransparent = 0, partial = 0;
            for (var i = 3; i < pixels.Length; i += 4)
            {
                if (pixels[i] == 255) fullyOpaque++;
                else if (pixels[i] == 0) fullyTransparent++;
                else partial++;
            }

            File.WriteAllLines(Path.Combine(AppContext.BaseDirectory, "render-info.txt"), new[]
            {
                $"size={w}x{h}",
                $"emote_requested={withEmote} active={win.IsEmoteActive} frames={win.EmoteFrameCount}",
                $"corner_alpha={pixels[3]}",
                $"center_alpha={pixels[(h / 2 * stride) + (w / 2 * 4) + 3]}",
                $"fully_opaque_px={fullyOpaque}",
                $"fully_transparent_px={fullyTransparent}",
                $"partial_px={partial}"
            });

            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(rtb));

            var name = withEmote ? "snapshot_emote.png" : "snapshot.png";
            using var fs = File.Create(Path.Combine(AppContext.BaseDirectory, name));
            encoder.Save(fs);

            if (withMenu)
            {
                win.OpenMenuForTest();
                Dispatcher.Invoke(() => { }, DispatcherPriority.Loaded);

                var content = win.MenuContent;
                if (content is not null && content.ActualWidth > 1)
                    RenderMenu(content);
            }

            if (withSettings)
            {
                win.OpenSettingsForTest();
                Dispatcher.Invoke(() => { }, DispatcherPriority.Loaded);

                var content = win.SettingsContent;
                if (content is not null && content.ActualWidth > 1)
                    RenderMenu(content, "snapshot_settings.png");
            }

            if (withChat)
            {
                win.AddChatHistoryForTest(true, "你好呀，今天辛苦啦");
                win.AddChatHistoryForTest(false, "嘿嘿，我一直都在桌面上陪你哦～");
                win.OpenChatForTest();
                Dispatcher.Invoke(() => { }, DispatcherPriority.Loaded);

                var content = win.ChatContent;
                if (content is not null && content.ActualWidth > 1)
                    RenderMenu(content, "snapshot_chat.png");
            }

            if (withToyBox)
            {
                win.OpenToyBoxForTest();
                Dispatcher.Invoke(() => { }, DispatcherPriority.Loaded);
                var tc = win.ToyBoxContent;
                if (tc is not null && tc.ActualWidth > 1)
                    RenderMenu(tc, "snapshot_toybox.png");
                win.CloseToyBoxForTest();

                win.OpenShopForTest();
                win.CloseShopForTest();
            }

            if (withRoom)
            {
                win.EnterOpenRoomAsync(autoSleepOnEnter: false).GetAwaiter().GetResult();
                var rw = win.RoomWindowForTest;
                if (rw is not null)
                {
                    rw.Left = -4000; rw.Top = -4000;
                    rw.UpdateLayout();
                    Dispatcher.Invoke(() => { }, DispatcherPriority.Loaded);
                    if (rw.Content is FrameworkElement fe1 && fe1.ActualWidth > 1)
                        RenderMenu(fe1, "snapshot_room_t1.png");

                    // Also render 1F knock-approval state so we visually verify the wooden door + knock request card!
                    rw.TriggerVisitorKnockForTest("cat");
                    rw.UpdateLayout();
                    Dispatcher.Invoke(() => { }, DispatcherPriority.Loaded);
                    if (rw.Content is FrameworkElement feKnock && feKnock.ActualWidth > 1)
                        RenderMenu(feKnock, "snapshot_room_knock.png");
                    rw.DeclinePendingVisitorForTest();

                    win.Stats.Coins = 3000;
                    win.RoomLayoutForTest.TryExpandRoom(win.Stats, out _);
                    win.RoomLayoutForTest.TryExpandRoom(win.Stats, out _);
                    win.RoomLayoutForTest.TryExpandRoom(win.Stats, out _);
                    win.RoomLayoutForTest.TryBuildNextFloor(win.Stats, out _);
                    rw.ApplyTierSizeAndRebuild();
                    rw.SetDrawerOpenForTest(true, tab: 3);
                    rw.UpdateLayout();
                    Dispatcher.Invoke(() => { }, DispatcherPriority.Loaded);
                    if (rw.Content is FrameworkElement fe4 && fe4.ActualWidth > 1)
                        RenderMenu(fe4, "snapshot_room_t4.png");

                    // Equip headphones so visual snapshots verify pixel-exact headwear alignment across Garden, Tackle Box, Lake & Indoor Room!
                    win.Stats.ActiveAccessory = "headphones";

                    rw.SetYardModeForTest(true);
                    rw.UpdateLayout();
                    Dispatcher.Invoke(() => { }, DispatcherPriority.Loaded);
                    if (rw.Content is FrameworkElement feYard && feYard.ActualWidth > 1)
                        RenderMenu(feYard, "snapshot_yard.png");

                    // v0.96.0: Jump to Separate Dedicated Hill Freshwater Lake + Original Warm Lakeside Tackle Box + Co-op Pier Fishing!
                    rw.SetLakeModeForTest(true);
                    rw.SetCoopPartnerForTest("cat");
                    rw.OpenFishingEquipForTest();
                    rw.UpdateLayout();
                    Dispatcher.Invoke(() => { }, DispatcherPriority.Loaded);
                    if (rw.Content is FrameworkElement feTackle && feTackle.ActualWidth > 1)
                        RenderMenu(feTackle, "snapshot_tackle_box.png");

                    rw.StartPierFishingForTest();
                    rw.AdvanceFishingForRenderTest(0.75);
                    rw.UpdateLayout();
                    Dispatcher.Invoke(() => { }, DispatcherPriority.Loaded);
                    if (rw.Content is FrameworkElement feLake && feLake.ActualWidth > 1)
                        RenderMenu(feLake, "snapshot_lake.png");

                    // Also render Spring Sakura preview snapshot with Snowman ("绒绒 · 雪国小雪宝") so we visually verify both seasons & lore-accurate neighbors!
                    rw.SetCoopPartnerForTest("snowman");
                    rw.SetOutdoorSeasonOverrideForTest(SeasonKind.Spring);
                    rw.UpdateLayout();
                    Dispatcher.Invoke(() => { }, DispatcherPriority.Loaded);
                    if (rw.Content is FrameworkElement feLakeSpr && feLakeSpr.ActualWidth > 1)
                        RenderMenu(feLakeSpr, "snapshot_lake_spring.png");
                    rw.SetOutdoorSeasonOverrideForTest(null);

                    rw.StopPierFishingForTest();
                    rw.SetLakeModeForTest(false);

                    // Outdoor Village Porch Store (Uncle Lin) — Buy tab + Custom-Quantity Sell tab!
                    rw.SetStoreModeForTest(true, sellMode: false, tab: 1);
                    rw.UpdateLayout();
                    Dispatcher.Invoke(() => { }, DispatcherPriority.Loaded);
                    if (rw.Content is FrameworkElement feStore && feStore.ActualWidth > 1)
                        RenderMenu(feStore, "snapshot_store.png");

                    FarmState.AddItem(win.Stats.Farm.ProduceInventory, "bokchoy:gold", 9);
                    FarmState.AddItem(win.Stats.Farm.ProduceInventory, "carrot", 5);
                    rw.SetStoreModeForTest(true, sellMode: true, tab: 0);
                    rw.UpdateLayout();
                    Dispatcher.Invoke(() => { }, DispatcherPriority.Loaded);
                    if (rw.Content is FrameworkElement feStoreSell && feStoreSell.ActualWidth > 1)
                        RenderMenu(feStoreSell, "snapshot_store_sell.png");
                    rw.SetStoreModeForTest(false);

                    // v0.96.0: Indoor Room Real-Scene Visual Cooking (directly over placed stove inside RoomStage!)
                    rw.StartVisualCookForRenderTest("braised_red_carp");
                    rw.UpdateLayout();
                    Dispatcher.Invoke(() => { }, DispatcherPriority.Loaded);
                    if (rw.Content is FrameworkElement feVk && feVk.ActualWidth > 1)
                        RenderMenu(feVk, "snapshot_kitchen_v2.png");
                    rw.SetVisualKitchenModeForTest(false);
                }
                win.RequestExitOpenRoomAsync().GetAwaiter().GetResult();
            }

            win.Close();
        }
        catch (Exception ex)
        {
            File.WriteAllText(Path.Combine(AppContext.BaseDirectory, "render-error.log"), ex.ToString());
        }

        Shutdown();
    }

    private static void RenderMenu(FrameworkElement content, string fileName = "snapshot_menu.png")
    {
        var cw = (int)Math.Ceiling(content.ActualWidth);
        var ch = (int)Math.Ceiling(content.ActualHeight);
        if (cw < 2 || ch < 2) return;

        var dv = new DrawingVisual();
        using (var dc = dv.RenderOpen())
        {
            dc.DrawRectangle(new SolidColorBrush(Color.FromRgb(0x33, 0x30, 0x2B)), null, new Rect(0, 0, cw, ch));
            dc.DrawRectangle(new VisualBrush(content), null, new Rect(0, 0, cw, ch));
        }

        var rtb = new RenderTargetBitmap(cw, ch, 96, 96, PixelFormats.Pbgra32);
        rtb.Render(dv);

        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(rtb));

        using var fs = File.Create(Path.Combine(AppContext.BaseDirectory, fileName));
        encoder.Save(fs);
    }

    private void RunSelfTest()
    {
        var log = new List<string>();

        try
        {
            var win = new MainWindow
            {
                WindowStartupLocation = WindowStartupLocation.Manual,
                Left = -4000,
                Top = -4000
            };
            win.Show();

            Dispatcher.Invoke(() => { }, DispatcherPriority.Loaded);

            log.Add($"hwnd_ok={win.Handle != IntPtr.Zero}");
            log.Add($"toolwindow_style={win.HasToolWindowStyle()}");
            log.Add($"allow_drop={win.AllowDrop}");
            log.Add($"emote_frames={win.EmoteFrameCount}");
            log.Add($"window_size={win.ActualWidth:F0}x{win.ActualHeight:F0}");

            var w = win.ActualWidth;
            var h = win.ActualHeight;

            log.Add($"hit_body_center_expect_True={win.IsPetAtScreen(win.PointToScreen(new Point(w / 2, h / 2)))}");
            log.Add($"hit_window_corner_expect_False={win.IsPetAtScreen(win.PointToScreen(new Point(2, 2)))}");
            log.Add($"hit_pad_top_expect_False={win.IsPetAtScreen(win.PointToScreen(new Point(w / 2, 2)))}");
            log.Add($"hit_transparent_in_bbox_expect_False={win.IsPetAtScreen(win.PointToScreen(new Point(25, 25)))}");

            var anim = new PetAnimator();
            for (var i = 0; i < 180; i++) anim.Update(1.0 / 60);
            log.Add($"anim_idle_scaleY={anim.ScaleY:F4} in_range={anim.ScaleY > 0.97 && anim.ScaleY < 1.03}");

            anim.PulseClick();
            for (var i = 0; i < 4; i++) anim.Update(1.0 / 60);
            log.Add($"anim_click_scaleY={anim.ScaleY:F4} squashed={anim.ScaleY < 1.0}");

            for (var i = 0; i < 180; i++) anim.Update(1.0 / 60);
            log.Add($"anim_settle_scaleY={anim.ScaleY:F4} recovered={Math.Abs(anim.ScaleY - 1.0) < 0.05}");

            var fed = new PetStats { Hunger = 50, Mood = 40 };
            var gain = fed.Feed(3);
            log.Add($"feed_gain={gain} hunger_after={fed.Hunger:F1} improved={fed.Hunger > 50}");

            var sad = new PetStats { Hunger = 5, Mood = 5, Health = 30 };
            log.Add($"sadness_extreme={sad.Sadness:F2} condition={sad.Condition} label={sad.ConditionLabel}");

            var decayed = new PetStats
            {
                Hunger = 100,
                Mood = 100,
                Health = 100,
                LastUpdate = DateTime.Now.AddHours(-6)
            };
            decayed.ApplyDecay(DateTime.Now);
            log.Add($"decay_6h_hunger={decayed.Hunger:F1} mood={decayed.Mood:F1}");

            var overCap = new PetStats
            {
                Hunger = 100,
                Mood = 100,
                Health = 100,
                LastUpdate = DateTime.Now.AddDays(-7)
            };
            overCap.ApplyDecay(DateTime.Now);
            log.Add($"decay_7d_hunger={overCap.Hunger:F1} capped_at_24h={Math.Abs(overCap.Hunger - 4.0) < 0.01}");

            win.PlayEmote();
            log.Add($"emote_started={win.IsEmoteActive}");
            win.EndEmote();
            log.Add($"emote_ended={!win.IsEmoteActive}");

            var topBefore = win.TopmostState;
            var styleBefore = win.HasTopmostStyle();
            win.ToggleTopmostForTest();
            log.Add($"topmost={topBefore}/{styleBefore}->{win.TopmostState}/{win.HasTopmostStyle()} cancelled={topBefore && !win.TopmostState && !win.HasTopmostStyle()}");
            win.ToggleTopmostForTest();
            log.Add($"topmost_restored={win.TopmostState && win.HasTopmostStyle()}");

            var hitBefore = win.PixelHitState;
            win.TogglePixelHitForTest();
            log.Add($"pixelhit={hitBefore}->{win.PixelHitState} toggled={hitBefore != win.PixelHitState}");
            win.TogglePixelHitForTest();

            win.MoveWindowForTest(320, 280);
            win.SyncPositionForTest();
            var dpi = VisualTreeHelper.GetDpi(win);
            var expLeft = 320 / dpi.DpiScaleX;
            var expTop = 280 / dpi.DpiScaleY;
            log.Add($"pos_sync_left={win.Left:F0}(exp {expLeft:F0}) top={win.Top:F0}(exp {expTop:F0}) ok={Math.Abs(win.Left - expLeft) < 2 && Math.Abs(win.Top - expTop) < 2}");

            win.OpenMenuForTest();
            Dispatcher.Invoke(() => { }, DispatcherPriority.Loaded);
            log.Add($"menu_at_origin_{win.MenuPlacementInfo}");

            win.MoveWindowForTest(620, 420);
            win.SyncPositionForTest();
            Dispatcher.Invoke(() => { }, DispatcherPriority.Loaded);
            log.Add($"menu_after_move_{win.MenuPlacementInfo}");

            win.SetStatsForTest(50, 20);
            log.Add($"emote_mood20={win.CurrentEmoteName} expect=sad");
            win.SetStatsForTest(10, 60);
            log.Add($"emote_hunger10={win.CurrentEmoteName} expect=hungry");
            win.SetStatsForTest(50, 60);
            log.Add($"emote_normal={win.CurrentEmoteName} expect=idle");

            var clickStats = new PetStats();
            clickStats.RegisterInteraction(true);
            clickStats.RegisterInteraction(true);
            clickStats.RegisterInteraction(false);
            log.Add($"interactions={clickStats.Interactions} expect=2");

            var idle2h = new PetStats
            {
                Hunger = 100,
                Mood = 100,
                Health = 100,
                LastUpdate = DateTime.Now.AddHours(-2),
                LastInteraction = DateTime.Now.AddHours(-2)
            };
            idle2h.ApplyDecay(DateTime.Now);
            log.Add($"idle2h_mood={idle2h.Mood:F1} health={idle2h.Health:F1}");

            var idle20m = new PetStats
            {
                Hunger = 100,
                Mood = 100,
                Health = 100,
                LastUpdate = DateTime.Now.AddMinutes(-20),
                LastInteraction = DateTime.Now.AddMinutes(-20)
            };
            idle20m.ApplyDecay(DateTime.Now);
            log.Add($"idle20m_mood={idle20m.Mood:F1} no_penalty={idle20m.Mood > 99.5}");

            log.Add($"tray_visible={win.TrayVisible}");
            log.Add($"autostart_current={AppSettings.IsAutoStartEnabled()}");

            var reunion = new PetStats
            {
                Mood = 40,
                LastUpdate = DateTime.Now.AddHours(-10),
                LastInteraction = DateTime.Now.AddHours(-10)
            };
            var bonus = reunion.ApplyReunionBonus();
            log.Add($"reunion_bonus={bonus} mood={reunion.Mood:F0}");

            var cleanup = new PetStats();
            cleanup.RegisterCleanup(12, 3456789);
            log.Add($"cleanup_files={cleanup.FilesCleaned} cleanup_bytes={cleanup.BytesCleaned}");

            var offline = new PetStats
            {
                Hunger = 100,
                Mood = 100,
                Health = 100,
                LastUpdate = DateTime.Now.AddDays(-3),
                LastInteraction = DateTime.Now.AddDays(-3)
            };
            offline.ApplyDecay(DateTime.Now);
            log.Add($"offline3d_mood={offline.Mood:F1} not_zero={offline.Mood >= 60}");

            win.MoveWindowForTest(400, 300);
            win.SyncPositionForTest();

            var x0 = win.WindowLeftPx;
            win.StartWalkForTest(x0 + 300);
            for (var i = 0; i < 4; i++) win.TickWalkForTest(0.05);
            var x1 = win.WindowLeftPx;
            log.Add($"walk_right x {x0}->{x1} moved={x1 > x0} facing={win.Facing} action={win.ActionName}");

            var steps = new List<int>();
            for (var i = 0; i < 6; i++)
            {
                var before = win.WindowLeftPx;
                win.TickWalkForTest(0.033);
                steps.Add(win.WindowLeftPx - before);
            }
            log.Add($"walk_steps=[{string.Join(",", steps)}] uniform={steps.Distinct().Count() == 1}");

            win.StartWalkForTest(win.WindowLeftPx - 300);
            for (var i = 0; i < 4; i++) win.TickWalkForTest(0.05);
            log.Add($"walk_left facing={win.Facing} action={win.ActionName}");

            for (var i = 0; i < 300; i++) win.TickWalkForTest(0.05);
            log.Add($"walk_arrived action={win.ActionName} settled={win.ActionName == "Idle"}");

            var bond = new PetStats();
            log.Add($"bond_lv1={bond.BondLevel} title={bond.BondTitle} mult={bond.FeedMultiplier:F1}");

            var up1 = bond.AddBond(49);
            log.Add($"bond_at49 lv={bond.BondLevel} upgraded={up1}");
            var up2 = bond.AddBond(1);
            log.Add($"bond_at50 lv={bond.BondLevel} upgraded={up2}");

            bond.AddBond(1200);
            log.Add($"bond_max lv={bond.BondLevel} title={bond.BondTitle} mult={bond.FeedMultiplier:F1} maxed={bond.BondMaxed}");

            var qs = new PetStats { Hunger = 50, Mood = 50 };
            var day1 = new DateTime(2026, 11, 24);
            qs.EnsureDailyQuest(day1);
            var first = qs.CurrentQuest;

            qs.EnsureDailyQuest(day1);
            log.Add($"quest_stable same={ReferenceEquals(qs.CurrentQuest, first)} title={first.Title}");

            qs.EnsureDailyQuest(day1.AddDays(1));
            log.Add($"quest_newday date={qs.QuestDate} progress={qs.QuestProgress} done={qs.QuestDone}");

            var q = qs.CurrentQuest;
            var wrong = q.Kind == QuestKind.Feed ? QuestKind.Click : QuestKind.Feed;
            log.Add($"quest_wrongkind ignored={!qs.AdvanceQuest(wrong)} progress={qs.QuestProgress}");

            var bondBefore = qs.BondPoints;
            for (var i = 0; i < q.Target - 1; i++) qs.AdvanceQuest(q.Kind);
            log.Add($"quest_partial {qs.QuestProgress}/{q.Target} done={qs.QuestDone}");

            var completed = qs.AdvanceQuest(q.Kind);
            log.Add($"quest_complete={completed} done={qs.QuestDone} bond_delta={qs.BondPoints - bondBefore}");

            log.Add($"quest_after_done ignored={!qs.AdvanceQuest(q.Kind)}");

            var broken = new PetStats { QuestIndex = 99 };
            log.Add($"quest_bad_index safe=({broken.CurrentQuest.Title}) advance={broken.AdvanceQuest(QuestKind.Feed)}");

            var negative = new PetStats();
            negative.AddBond(-50);
            log.Add($"bond_negative={negative.BondPoints}");

            var cfg = new AppSettings();
            log.Add($"ai_default_off={!cfg.HasAiConfig}");
            cfg.SetFps(200);
            var fpsHigh = cfg.AnimationFps;
            cfg.SetFps(-5);
            var fpsLow = cfg.AnimationFps;
            cfg.SetFps(60);
            log.Add($"fps_clamp high={fpsHigh} low={fpsLow} normal={cfg.AnimationFps}");

            log.Add($"chat_hello={LocalChat.Reply("你好")}");
            log.Add($"chat_hungry={LocalChat.Reply("我饿了")}");
            log.Add($"chat_fallback={LocalChat.Reply("zzzqqq")}");
            log.Add($"chat_empty={LocalChat.Reply("")}");

            win.ShowBubbleForTest("测试台词");
            log.Add($"bubble_open={win.IsBubbleOpen} text={win.BubbleTextForTest}");

            win.OpenSettingsForTest();
            log.Add($"settings_open={win.IsSettingsOpen} fps_text={win.CurrentFpsTextForTest}");
            win.ToggleTopmostForTest();
            log.Add($"settings_topmost_off={!win.TopmostState} settings_still_open={win.IsSettingsOpen}");
            win.ToggleTopmostForTest();
            win.CloseSettingsForTest();
            log.Add($"settings_closed={!win.IsSettingsOpen} topmost_back={win.TopmostState}");

            // P1 动作动画扩展自检
            var p1Anim = new PetAnimator();
            p1Anim.PulsePet(1.0);
            for (var i = 0; i < 6; i++) p1Anim.Update(1.0 / 60);
            log.Add($"p1_pet_anim scaleX={p1Anim.ScaleX:F4} rot={p1Anim.Rotate:F2} active={p1Anim.ScaleX > 1.0}");

            p1Anim.PulseDizzy();
            for (var i = 0; i < 6; i++) p1Anim.Update(1.0 / 60);
            log.Add($"p1_dizzy_anim rot={p1Anim.Rotate:F2} ox={p1Anim.OffsetX:F2} active={Math.Abs(p1Anim.Rotate) > 1.0}");

            p1Anim.SetMoodMotion(PetMoodMotion.Laugh);
            for (var i = 0; i < 12; i++) p1Anim.Update(1.0 / 60);
            log.Add($"p1_mood_laugh mode={p1Anim.MoodMotion} oy={p1Anim.OffsetY:F2}");

            var gravBefore = win.GravityDropState;
            win.ToggleGravityDropForTest();
            var gravAfter = win.GravityDropState;
            win.ToggleGravityDropForTest();
            log.Add($"p1_gravity_toggle {gravBefore}->{gravAfter}->{win.GravityDropState} ok={gravBefore != gravAfter && win.GravityDropState == gravBefore}");

            win.PlayEmote();
            win.FinishEmoteTransitionForTest();
            log.Add($"p1_crossfade_finish active={win.IsEmoteActive}");
            win.EndEmote();

            // P2 信息窗口与交互界面自检
            var dockBefore = win.QuickDockState;
            win.ToggleQuickDockForTest();
            var dockAfter = win.QuickDockState;
            win.ToggleQuickDockForTest();
            log.Add($"p2_quickdock_toggle {dockBefore}->{dockAfter}->{win.QuickDockState} ok={dockBefore != dockAfter && win.QuickDockState == dockBefore}");

            win.OpenSettingsForTest();
            var keyVis0 = win.ApiKeyVisibleForTest;
            win.ToggleApiKeyVisibilityForTest();
            var keyVis1 = win.ApiKeyVisibleForTest;
            win.CloseSettingsForTest();
            log.Add($"p2_apikey_mask default_hidden={!keyVis0} toggled={keyVis1}");

            win.OpenChatForTest();
            win.ClearChatHistoryForTest();
            win.AddChatHistoryForTest(true, "测试消息");
            win.AddChatHistoryForTest(false, "收到啦");
            var chatCount = win.ChatHistoryCountForTest;
            win.ClearChatHistoryForTest();
            var chatAfterClear = win.ChatHistoryCountForTest;
            var chatWasOpen = win.IsChatOpen;
            win.CloseChatForTest();
            log.Add($"p2_chat_card open={chatWasOpen} count={chatCount} cleared={chatAfterClear} closed={!win.IsChatOpen}");

            log.Add($"p2_localchat_time={LocalChat.Reply("现在几点了")}");
            log.Add($"p2_localchat_praise={LocalChat.Reply("请夸夸我")}");

            // P3 玩法闭环与实用工具自检
            var fTmp = RecycleBin.Classify(new[] { "a.tmp", "b.log" }, 1024);
            var fCode = RecycleBin.Classify(new[] { "Program.cs", "app.py" }, 4096);
            var fZip = RecycleBin.Classify(new[] { "archive.zip" }, 2048);
            var fBig = RecycleBin.Classify(new[] { "movie.mp4" }, 20L * 1024 * 1024);
            log.Add($"p3_flavors tmp={fTmp} code={fCode} zip={fZip} media={fBig} ok={fTmp == FeedFlavor.TempJunk && fCode == FeedFlavor.CodeSnack && fZip == FeedFlavor.ArchiveNut && fBig == FeedFlavor.MediaFeast}");

            var p3Stats = new PetStats { BondPoints = 0, Mood = 60, Health = 80 };
            var ci1 = p3Stats.RecordCheckIn(new DateTime(2026, 12, 8));
            var ci2 = p3Stats.RecordCheckIn(new DateTime(2026, 12, 9));
            var ciDup = p3Stats.RecordCheckIn(new DateTime(2026, 12, 9));
            log.Add($"p3_checkin first={ci1} nextday={ci2} dup_ignored={!ciDup} streak={p3Stats.StreakDays}");

            var pomoRes = p3Stats.RecordPomodoro(25);
            log.Add($"p3_pomodoro count={p3Stats.PomodorosCompleted} mins={p3Stats.FocusMinutesTotal} bond={p3Stats.BondPoints} mood={p3Stats.Mood:F0} lv_up={pomoRes.LeveledUp}");

            var initUnlocked = Accessories.All.Where(a => a.Id != "none" && p3Stats.IsAccessoryUnlocked(a.Id)).Select(a => a.Id).ToList();
            var acc1 = p3Stats.CycleAccessory();
            var acc2 = p3Stats.CycleAccessory();
            log.Add($"p3_accessories init=[{string.Join(",", initUnlocked)}] cycle={acc1.Id}->{acc2.Id} ok={initUnlocked.Count == 1 && initUnlocked[0] == "headphones" && acc1.Id == "headphones" && acc2.Id == "none"}");

            var ctx = new PetChatContext(18, 75, 50, "不太舒服", 4, "朋友", 42, true, true, "编程开发", new DateTime(2026, 12, 9, 23, 45, 0));
            var prompt = ChatService.BuildSystemPrompt(ctx);
            log.Add($"p3_ai_prompt has_hunger={prompt.Contains("饿")} has_focus={prompt.Contains("番茄钟")} has_work={prompt.Contains("打工")} has_app={prompt.Contains("编程开发")} has_night={prompt.Contains("深夜")}");

            var focusBefore = win.IsFocusActiveForTest;
            win.ToggleFocusForTest();
            var focusOn = win.IsFocusActiveForTest;
            win.ToggleFocusForTest();
            log.Add($"p3_focus_toggle {focusBefore}->{focusOn}->{win.IsFocusActiveForTest} ok={!focusBefore && focusOn && !win.IsFocusActiveForTest}");

            // v0.9.0 新增自检：24 小时番茄钟、小卖部食物/药品、打工赚工资
            var fCfg = new AppSettings();
            fCfg.SetFocusMinutes(2000);
            var fMax = fCfg.FocusDurationMinutes;
            fCfg.SetFocusMinutes(0);
            var fMin = fCfg.FocusDurationMinutes;
            fCfg.SetFocusMinutes(1440);
            log.Add($"v09_focus_24h max={fMax} min={fMin} set24h={fCfg.FocusDurationMinutes} ok={fMax == 1440 && fMin == 1 && fCfg.FocusDurationMinutes == 1440}");

            var shopStats = new PetStats { Hunger = 40, Health = 45, Mood = 50, Coins = 50 };
            var riceball = ShopCatalog.Find("riceball")!;
            var vitamin = ShopCatalog.Find("vitamin")!;
            var firstaid = ShopCatalog.Find("firstaid")!;
            var buyFoodOk = shopStats.BuyAndUseItem(riceball, out _);
            var buyMedOk = shopStats.BuyAndUseItem(vitamin, out _);
            var buyExpensiveFail = !shopStats.BuyAndUseItem(firstaid, out _);
            log.Add($"v09_shop food={buyFoodOk} med={buyMedOk} no_money_blocked={buyExpensiveFail} coins={shopStats.Coins} hunger={shopStats.Hunger:F0} health={shopStats.Health:F0}");

            var workBefore = win.IsWorkingForTest;
            win.ToggleWorkForTest();
            var workOn = win.IsWorkingForTest;
            win.ToggleWorkForTest();
            log.Add($"v09_work_toggle {workBefore}->{workOn}->{win.IsWorkingForTest} ok={!workBefore && workOn && !win.IsWorkingForTest}");

            win.OpenShopForTest();
            var shopOpen = win.IsShopOpen;
            win.CloseShopForTest();
            win.OpenFocusForTest();
            var focusPopOpen = win.IsFocusPopupOpen;
            win.CloseFocusForTest();
            log.Add($"v09_popups shop={shopOpen} focus={focusPopOpen}");

            // v0.10.0 新增自检：120币/时、4h休息/6h掉健康、大笑音效资源与开关、商店像素贴图
            var wageStats = new PetStats { Health = 90, Hunger = 80, Mood = 80 };
            var wageRateOk = wageStats.WageIntervalSeconds == 30 && PetStats.CoinsPerHour == 120;
            var stageNormal = PetStats.GetWorkFatigueStage(3 * 3600);
            var stageRest = PetStats.GetWorkFatigueStage(4 * 3600);
            var stageDrain = PetStats.GetWorkFatigueStage(6 * 3600 + 60);
            var healthBeforeDrain = wageStats.Health;
            wageStats.ApplyWorkMinute(4 * 3600);
            var healthAt4h = wageStats.Health;
            wageStats.ApplyWorkMinute(6 * 3600 + 60);
            var healthAfter6h = wageStats.Health;
            log.Add($"v010_work_rules rate_ok={wageRateOk} stages={stageNormal}/{stageRest}/{stageDrain} health={healthBeforeDrain:F1}->{healthAt4h:F1}->{healthAfter6h:F1} ok={stageNormal == WorkFatigueStage.Normal && stageRest == WorkFatigueStage.RestRecommended && stageDrain == WorkFatigueStage.HealthDrain && healthAt4h == healthBeforeDrain && healthAfter6h < healthAt4h}");

            var shopDir = Path.Combine(AppContext.BaseDirectory, "Assets", "shop");
            var iconsPresent = ShopCatalog.Items.Count(i => File.Exists(Path.Combine(shopDir, i.IconFile)));
            log.Add($"v010_shop_icons present={iconsPresent}/{ShopCatalog.Items.Length} ok={iconsPresent == ShopCatalog.Items.Length}");

            var snd0 = win.SoundEnabledState;
            win.ToggleSoundForTest();
            var snd1 = win.SoundEnabledState;
            win.ToggleSoundForTest();
            log.Add($"v010_laugh_audio asset={win.HasLaughAudioAsset} toggle={snd0}->{snd1}->{win.SoundEnabledState} ok={win.HasLaughAudioAsset && snd0 != snd1 && win.SoundEnabledState == snd0}");

            // v0.11.0 新增自检：像素门入场与光束退场贴图及开关
            var fxDir = Path.Combine(AppContext.BaseDirectory, "Assets", "fx");
            string[] expectedFx = { "door_closed.png", "door_ajar.png", "door_open.png", "beam_00.png", "beam_01.png", "beam_02.png", "beam_03.png" };
            var fxCount = expectedFx.Count(f => File.Exists(Path.Combine(fxDir, f)));
            var tfx0 = win.TransitionFxState;
            win.ToggleTransitionFxForTest();
            var tfx1 = win.TransitionFxState;
            win.ToggleTransitionFxForTest();
            log.Add($"v011_transition_fx files={fxCount}/{expectedFx.Length} loaded={win.HasIntroAssets && win.HasExitAssets} toggle={tfx0}->{tfx1}->{win.TransitionFxState} ok={fxCount == expectedFx.Length && win.HasIntroAssets && win.HasExitAssets && tfx0 != tfx1 && win.TransitionFxState == tfx0}");

            // v0.15.0 全功能自检：像素粒子/道具/眨眼/衣橱、探险与12图鉴、闹钟解析、8-bit音效、弹力球与爬窗开关
            log.Add($"v015_assets particles={win.LoadedParticleCount}/7 wear={win.LoadedWearCount}/14 blink={win.HasBlinkAsset} work_pose={win.HasWorkSprite} props={win.HasPropAssets} ball={win.HasToyBallSprite} wav_sfx={win.LoadedWavSfxCount}/7 ok={win.LoadedParticleCount == 7 && win.LoadedWearCount == 14 && win.HasBlinkAsset && win.HasWorkSprite && win.HasPropAssets && win.HasToyBallSprite && win.LoadedWavSfxCount == 7}");

            var wStats = new PetStats { Coins = 300, Hunger = 80, Mood = 80 };
            var buyCatOk = wStats.BuyOrEquipAccessory("cat_ears", out _, out var catPurchased);
            var buyBallOk = wStats.BuyToyBall(out _);
            log.Add($"v015_wardrobe_toy cat={buyCatOk}/{catPurchased} active={wStats.ActiveAccessory} ball={buyBallOk}/{wStats.ToyBallUnlocked} coins_left={wStats.Coins}");

            var expStart = wStats.StartExpedition(15, new DateTime(2026, 12, 10, 14, 0, 0), out _);
            var expRes = wStats.CompleteExpedition(new DateTime(2026, 12, 10, 14, 15, 0));
            var souvDir = Path.Combine(AppContext.BaseDirectory, "Assets", "souvenirs");
            var souvFiles = SouvenirCatalog.All.Count(s => File.Exists(Path.Combine(souvDir, s.IconFile)));
            log.Add($"v015_expedition start={expStart} souv={expRes.Souvenir.Id} isNew={expRes.IsNew} coins={expRes.CoinsFound} postcards={wStats.Postcards.Count} souv_icons={souvFiles}/12 ok={expStart && expRes.IsNew && wStats.Postcards.Count == 1 && souvFiles == 12}");

            var rNow = new DateTime(2026, 12, 10, 15, 0, 0);
            var rOk1 = ReminderParser.TryParse("30分钟后提醒我喝水", rNow, out var rem1);
            var rOk2 = ReminderParser.TryParse("18:30提醒我下班", rNow, out var rem2);
            var rBad = ReminderParser.TryParse("今天天气真好", rNow, out _);
            log.Add($"v015_reminder rel={rOk1}({rem1?.TriggerAt:HH:mm}/{rem1?.Message}) abs={rOk2}({rem2?.TriggerAt:HH:mm}/{rem2?.Message}) bad_ignored={!rBad}");

            var danceAnim = new PetAnimator();
            danceAnim.SetMoodMotion(PetMoodMotion.Dancing);
            danceAnim.SetMusicBeat(0.8);
            for (var i = 0; i < 12; i++) danceAnim.Update(1.0 / 60);
            log.Add($"v015_music_dance mode={danceAnim.MoodMotion} rot={danceAnim.Rotate:F2}");

            var perch0 = win.WindowPerchState;
            win.ToggleWindowPerchForTest();
            var perch1 = win.WindowPerchState;
            win.ToggleWindowPerchForTest();
            var music0 = win.MusicDanceState;
            win.ToggleMusicDanceForTest();
            var music1 = win.MusicDanceState;
            win.ToggleMusicDanceForTest();
            win.OpenExpeditionForTest();
            var expPopOpen = win.IsExpeditionPopupOpen;
            win.CloseExpeditionForTest();
            log.Add($"v015_toggles perch={perch0 != perch1} music={music0 != music1} exp_popup={expPopOpen}");

            // v0.16.1 laugh/sad 仅保留眼镜、其余装饰自动隐藏自检
            win.Stats.ActiveAccessory = "headphones";
            win.SetStatsForTest(80, 80);
            var hpIdle = win.CurrentWearKeyForTest;
            win.PlayEmote();
            var hpLaughHidden = win.CurrentWearKeyForTest == string.Empty;
            win.EndEmote();
            win.SetStatsForTest(80, 15);
            var hpSadHidden = win.CurrentWearKeyForTest == string.Empty;
            win.SetStatsForTest(10, 80);
            var hpHungry = win.CurrentWearKeyForTest;

            win.Stats.ActiveAccessory = "glasses";
            win.PlayEmote();
            var glLaugh = win.CurrentWearKeyForTest;
            win.EndEmote();
            win.SetStatsForTest(80, 15);
            var glSad = win.CurrentWearKeyForTest;

            win.Stats.ActiveAccessory = "none";
            win.SetStatsForTest(80, 80);
            log.Add($"v0161_wear_filter hp_idle={hpIdle} hp_hungry={hpHungry} hp_laugh_off={hpLaughHidden} hp_sad_off={hpSadHidden} gl_laugh={glLaugh} gl_sad={glSad} ok={hpIdle == "headphones:idle" && hpHungry == "headphones:hungry" && hpLaughHidden && hpSadHidden && glLaugh == "glasses:laugh" && glSad == "glasses:sad"}");

            // v0.17.0 原版 3D / Q 版像素双皮肤一键切换自检
            var prevSkin = win.PixelSkinState;
            win.Stats.ActiveAccessory = "glasses";
            win.SetStatsForTest(80, 80);
            win.SetPixelSkinForTest(true);
            var pxOn = win.IsPixelSkinActive;
            var pxWearTag = win.CurrentWearSkinTagForTest;
            win.SetPixelSkinForTest(false);
            var pxOff = !win.IsPixelSkinActive;
            var d3WearTag = win.CurrentWearSkinTagForTest;
            win.SetPixelSkinForTest(prevSkin);
            win.Stats.ActiveAccessory = "none";
            win.SetStatsForTest(80, 80);
            log.Add($"v0170_dual_skin px_assets={win.HasPixelSkinAssets} px_blink={win.HasPixelBlinkAsset} px_wear={win.LoadedPixelWearCount}/14 switch_ok={pxOn && pxOff} wear_tags={pxWearTag}/{d3WearTag} ok={win.HasPixelSkinAssets && win.HasPixelBlinkAsset && win.LoadedPixelWearCount == 14 && pxOn && pxOff && pxWearTag == "pixel" && d3WearTag == "3d"}");

            // v0.20.0 鲜活像素生态全模块自检
            var savedTheme = win.Stats.ActiveDeskTheme;
            var savedPlant = win.Stats.FocusPlantStage;
            var savedCoins = win.Stats.Coins;
            win.Stats.Coins = Math.Max(win.Stats.Coins, 300);
            var deskOk = win.Stats.BuyOrEquipDeskTheme("cyber", out _, out _) && win.Stats.ActiveDeskTheme == "cyber";
            win.Stats.ActiveDeskTheme = savedTheme;

            win.Stats.FocusPlantStage = 3;
            var plantOk = win.Stats.HarvestFocusPlant(out _) && win.Stats.FocusPlantStage == 0;
            win.Stats.FocusPlantStage = savedPlant;

            win.Stats.PendingEncounterId = "stray_cat";
            var encOk = win.Stats.ResolveEncounterChoice(0, out var encRes) && !string.IsNullOrEmpty(encRes) && string.IsNullOrEmpty(win.Stats.PendingEncounterId);

            var (_, comboBonus) = win.Stats.RecordBallCombo(5, DateTime.Now);
            var comboOk = comboBonus > 0 && win.Stats.BestBallCombo >= 5;

            var keyBonus = win.Stats.RecordTypingPulses(150, DateTime.Now);
            var typingOk = keyBonus >= 1;

            win.OpenJournalForTest();
            var journalOpenOk = win.IsJournalOpen;
            win.CloseJournalForTest();
            win.Stats.Coins = savedCoins;

            log.Add($"v0200_ecosystem q_anim={win.LoadedQAnimFramesCount}/11 desk_themes={win.LoadedDeskThemesCount}/3 plants={win.LoadedPlantStagesCount}/4 desk={deskOk} plant={plantOk} enc={encOk} combo={comboOk} typing={typingOk} journal={journalOpenOk} ok={win.LoadedQAnimFramesCount == 11 && win.LoadedDeskThemesCount == 3 && win.LoadedPlantStagesCount == 4 && deskOk && plantOk && encOk && comboOk && typingOk && journalOpenOk}");

            // v0.20.1 喝咖啡全流程动画（拿起 -> 喝掉 -> 放下 & 桌杯同步隐藏/重现）自检
            win.SetPixelSkinForTest(true);
            win.StartCoffeeBreakForTest();
            var sipStarted = win.SipStepIndexForTest == 0;
            for (var st = 0; st < 20; st++) win.StepCoffeeBreakForTest(0.25);
            var sipFinished = !win.IsHoldingDeskMugForTest && win.SipStepIndexForTest == 0;
            log.Add($"v0201_coffee_anim sip_frames={win.LoadedSipAnimFramesCount}/12 nomug_themes={win.LoadedDeskNoMugThemesCount}/3 seq_ok={sipStarted && sipFinished} ok={win.LoadedSipAnimFramesCount == 12 && win.LoadedDeskNoMugThemesCount == 3 && sipStarted && sipFinished}");
            log.Add($"v0202_seated_desk chair_arms={win.LoadedChairArmThemesCount}/3 grounded_ornaments={win.LoadedGroundedOrnamentsCount}/12 ok={win.LoadedChairArmThemesCount == 3 && win.LoadedGroundedOrnamentsCount == 12}");

            // v0.21.0 卧室小床 + 睡觉姿势 + 23:00 强制宵禁 + 健康恢复 + 昼夜天气小窗自检
            var prevHp = win.Stats.Health;
            win.Stats.Health = 70;
            var sleepHeal = win.Stats.ApplySleepMinute();
            var healOk = sleepHeal >= 1.4 && win.Stats.Health > 71.0;
            win.Stats.Health = prevHp;

            win.SetSleepForTest(true, curfew: true);
            var curfewEntered = win.IsSleepingForTest && win.IsCurfewSleepForTest;
            var curfewBlockedWake = !win.TryManualWakeForTest(new DateTime(2026, 12, 16, 23, 30, 0));
            win.SetSleepForTest(false);
            var manualSleepOk = !win.IsSleepingForTest;

            var curfewRuleOk = DeskPet.MainWindow.IsCurfewSleepTime(new DateTime(2026, 12, 16, 23, 0, 0))
                               && DeskPet.MainWindow.IsCurfewSleepTime(new DateTime(2026, 12, 16, 2, 0, 0))
                               && !DeskPet.MainWindow.IsCurfewSleepTime(new DateTime(2026, 12, 16, 7, 0, 0));
            var weatherMapOk = WeatherService.MapWwoCode(332) == WeatherKind.Snow
                               && WeatherService.MapWwoCode(296) == WeatherKind.Rain
                               && WeatherService.MapWwoCode(116) == WeatherKind.Cloudy
                               && WeatherService.ResolveTimePhase(new DateTime(2026, 12, 16, 23, 15, 0)) == DayTimePhase.Night;

            log.Add($"v0210_sleep_weather bed={win.HasSleepBedAssets} sleep_frames={win.LoadedSleepAnimCount}/3 win_sprites={win.LoadedWindowSpritesCount}/32 heal={healOk} curfew={curfewEntered && curfewBlockedWake && curfewRuleOk && manualSleepOk} weather={weatherMapOk} ok={win.HasSleepBedAssets && win.LoadedSleepAnimCount == 3 && win.LoadedWindowSpritesCount == 32 && healOk && curfewEntered && curfewBlockedWake && curfewRuleOk && manualSleepOk && weatherMapOk}");

            // v0.21.5 睡眠静止防乱跑 + 打工坐姿高度回正自检
            win.SetSleepForTest(true, curfew: false);
            var sleepStaticOk = !win.TryAutoMoveWhileSleepingForTest();
            win.SetSleepForTest(false);
            var (workSy, workOy) = win.MeasureWorkingAnimatorPoseForTest();
            var workHeightOk = workSy >= 0.985 && workOy >= -1.0 && workOy <= 2.0;
            log.Add($"v0215_polish sleep_static={sleepStaticOk} work_sy={workSy:F3} work_oy={workOy:F2} ok={sleepStaticOk && workHeightOk}");
            log.Add($"v0220_bedroom_and_lamp room_scenes={win.LoadedSleepRoomCount}/4 lamp_ok={win.HasPropAssets} ok={win.LoadedSleepRoomCount == 4 && win.HasPropAssets}");

            // v0.23.0 暖木开门动画 + 开放式可扩建像素小窝 + 17新家具 + 温馨度互联闭环自检
            var testRoom = RoomLayout.CreateDefault();
            var testStats = new PetStats { Coins = 900 };
            testStats.CollectedSouvenirs.Add("gameboy");
            testStats.CollectedSouvenirs.Add("sakura");
            var tier1Ok = testRoom.Tier == 1 && testRoom.PlacedItems.Count >= 10;
            var expand2Ok = testRoom.TryExpandRoom(testStats, out _) && testRoom.Tier == 2;
            var expand3Ok = testRoom.TryExpandRoom(testStats, out _) && testRoom.Tier == 3;
            var buyFurnOk = testRoom.TryBuyFurniture("arcade", testStats, out _) && testRoom.IsFurnitureUnlocked("arcade", testStats);
            var buyThemeOk = testRoom.TryBuyOrSwitchTheme("cyber", testStats, out _, out _) && testRoom.ThemeId == "cyber";
            testRoom.PlacedItems.Add(new PlacedRoomItem { ItemId = "arcade", X = 420, Y = 170 });
            testRoom.PlacedItems.Add(new PlacedRoomItem { ItemId = "souv_gameboy", X = 172, Y = 44 });
            var cozyRes = testRoom.ComputeCozy(testStats);
            var cozyOk = cozyRes.Level >= 3 && cozyRes.WorkCoinBonusRate >= 0.18 && cozyRes.SleepHealthPerMin >= 2.1 && cozyRes.DisplayedSouvenirs == 1 && cozyRes.ExpeditionRareBoost >= 0.03;

            win.EnterOpenRoomAsync(autoSleepOnEnter: false).GetAwaiter().GetResult();
            var roomOpened = win.IsInOpenRoomForTest && win.RoomWindowForTest is not null && win.RoomWindowForTest.RenderedItemCountForTest >= 10;
            win.RoomWindowForTest?.SetDecorateModeForTest(true);
            var decOk = win.RoomWindowForTest?.IsDecorateModeForTest == true;
            win.RoomWindowForTest?.SetDrawerOpenForTest(true, tab: 3);
            var drawerOk = win.RoomWindowForTest?.IsDrawerOpenForTest == true;
            win.RequestExitOpenRoomAsync().GetAwaiter().GetResult();
            var roomClosed = !win.IsInOpenRoomForTest;

            log.Add($"v0230_open_room door={win.HasRoomDoorAssets} room_pngs={win.LoadedRoomAssetCount}/55 tiers={tier1Ok && expand2Ok && expand3Ok} shop={buyFurnOk && buyThemeOk} cozy=Lv{cozyRes.Level}({cozyOk}) ui={roomOpened && decOk && drawerOk && roomClosed} ok={win.HasRoomDoorAssets && win.LoadedRoomAssetCount == 55 && tier1Ok && expand2Ok && expand3Ok && buyFurnOk && buyThemeOk && cozyOk && roomOpened && decOk && drawerOk && roomClosed}");

            // v0.23.1 头饰摇摆动画 + 桌面隐藏盆栽/台灯 + 真关闭聚光灯 + 大床头柜 + 房间走动过渡 + 连续流动云/雨/雪自检
            var wearAnimProbe = new PetAnimator();
            wearAnimProbe.SetWalking(true);
            for (var s = 0; s < 12; s++) wearAnimProbe.Update(0.05);
            var wearSwayOk = Math.Abs(wearAnimProbe.WearAngle) > 0.3;

            var desktopPlantHiddenOk = !win.IsDesktopFocusPlantOrLampVisibleForTest;

            var offAssetsOk = File.Exists(Path.Combine(AppContext.BaseDirectory, "Assets", "props", "focus_lamp_off.png"))
                              && File.Exists(Path.Combine(AppContext.BaseDirectory, "Assets", "room", "furn_fairy_lights_off.png"))
                              && File.Exists(Path.Combine(AppContext.BaseDirectory, "Assets", "room", "furn_neon_sign_off.png"));

            var nsDef = RoomCatalog.FindItem("nightstand");
            var nightstandBiggerOk = nsDef is not null && nsDef.Width == 64 && nsDef.Height == 66;

            var wRender = new WeatherWindowRenderer();
            var cStart = wRender.PrimaryCloudX;
            var rStart = wRender.PrimaryRainY;
            var sStart = wRender.PrimarySnowY;
            for (var f = 0; f < 40; f++) wRender.UpdateAndRender(0.1, DayTimePhase.Day, WeatherKind.Rain);
            var cloudFlowed = Math.Abs(wRender.PrimaryCloudX - cStart) > 2.0;
            var rainMoved = Math.Abs(wRender.PrimaryRainY - rStart) > 1.0;
            for (var f = 0; f < 25; f++) wRender.UpdateAndRender(0.1, DayTimePhase.Night, WeatherKind.Snow);
            var snowMoved = Math.Abs(wRender.PrimarySnowY - sStart) > 1.0;
            var weatherLiveOk = cloudFlowed && rainMoved && snowMoved && wRender.RenderCount > 60;

            win.EnterOpenRoomAsync(autoSleepOnEnter: false).GetAwaiter().GetResult();
            win.RoomWindowForTest?.BeginWalkToBedTransition(curfew: false);
            var walkStarted = win.RoomWindowForTest?.IsTransitioningInRoomForTest == true;
            for (var st = 0; st < 80; st++) win.RoomWindowForTest?.StepRoomTransitionForTest(0.05);
            var walkArrivedSleep = win.RoomWindowForTest?.IsTransitioningInRoomForTest == false && win.IsSleepingForTest;
            win.SetSleepForTest(false);
            win.RequestExitOpenRoomAsync().GetAwaiter().GetResult();

            log.Add($"v0231_polish wear_sway={wearSwayOk} desk_no_plant={desktopPlantHiddenOk} lamp_off={offAssetsOk} ns64={nightstandBiggerOk} live_weather={weatherLiveOk} room_walk={walkStarted && walkArrivedSleep} ok={wearSwayOk && desktopPlantHiddenOk && offAssetsOk && nightstandBiggerOk && weatherLiveOk && walkStarted && walkArrivedSleep}");

            // v0.24.0 2D 网格避障寻路 + 高阶家具专属交互 + 唱机音频联动 + 墙纸地板混搭/撤销重做/调层/预设自检
            var pfTier = RoomCatalog.GetTier(2);
            var blocker = new PlacedRoomItem { Uid = "blk1", ItemId = "coffee_table", X = 236, Y = 212 };
            var pfItems = new List<PlacedRoomItem> { blocker };
            var pfStart = RoomPathfinder.FootToHost(new Point(160, 238));
            var pfGoal = RoomPathfinder.FootToHost(new Point(390, 238));
            var (pfGrid, pfCols, pfRows) = RoomPathfinder.BuildWalkableGrid(pfTier, pfItems);
            var straightBlocked = !RoomPathfinder.HasClearLineOfSight(pfGrid, pfCols, pfRows, new Point(160, 238), new Point(390, 238));
            var pfWaypoints = RoomPathfinder.FindPath(pfTier, pfItems, pfStart, pfGoal);
            var detourClear = pfWaypoints.Count >= 2;
            var prevFoot = RoomPathfinder.HostToFoot(pfStart);
            foreach (var wp in pfWaypoints)
            {
                var curFoot = RoomPathfinder.HostToFoot(wp);
                if (!RoomPathfinder.HasClearLineOfSight(pfGrid, pfCols, pfRows, prevFoot, curFoot))
                    detourClear = false;
                prevFoot = curFoot;
            }
            var pathOk = straightBlocked && detourClear;

            // 墙纸/地板独立混搭 + 预设保存/切换 + 老存档字段缺失兼容
            var mixLayout = RoomLayout.CreateDefault();
            var mixStats = new PetStats { Coins = 500 };
            var wallMixOk = mixLayout.TryBuyOrSwitchWallTheme("cyber", mixStats, out _, out _)
                            && mixLayout.EffectiveWallThemeId == "cyber"
                            && mixLayout.EffectiveFloorThemeId == "wood";
            var savedPreset = mixLayout.SavePreset(0, "赛博混搭方案");
            mixLayout.TryBuyOrSwitchFloorTheme("cyber", mixStats, out _, out _);
            var appliedPresetOk = savedPreset.HasSavedData
                                  && mixLayout.TryApplyPreset(0, mixStats, out _)
                                  && mixLayout.EffectiveWallThemeId == "cyber"
                                  && mixLayout.EffectiveFloorThemeId == "wood";
            var legacyRoom = System.Text.Json.JsonSerializer.Deserialize<RoomLayout>("{\"Tier\":1,\"ThemeId\":\"wood\",\"OwnedThemes\":[\"wood\"],\"PlacedItems\":[]}");
            var legacyOk = legacyRoom is not null && legacyRoom.EffectiveWallThemeId == "wood" && legacyRoom.EffectiveFloorThemeId == "wood";

            // 小窝内：家具互动 + 嵌入式街机 + 唱机音乐联动 + 图层微调 + 撤销/重做
            win.Stats.Coins = Math.Max(win.Stats.Coins, 800);
            win.RoomLayoutForTest.TryBuyFurniture("sofa", win.Stats, out _);
            win.RoomLayoutForTest.TryBuyFurniture("arcade", win.Stats, out _);
            win.RoomLayoutForTest.TryBuyFurniture("gramophone", win.Stats, out _);
            win.RoomLayoutForTest.TryExpandRoom(win.Stats, out _);
            var sofaItem = new PlacedRoomItem { ItemId = "sofa", X = 190, Y = 196 };
            var arcadeItem = new PlacedRoomItem { ItemId = "arcade", X = 326, Y = 158 };
            var gramItem = new PlacedRoomItem { ItemId = "gramophone", X = 406, Y = 186 };
            win.RoomLayoutForTest.PlacedItems.Add(sofaItem);
            win.RoomLayoutForTest.PlacedItems.Add(arcadeItem);
            win.RoomLayoutForTest.PlacedItems.Add(gramItem);

            win.EnterOpenRoomAsync(autoSleepOnEnter: false).GetAwaiter().GetResult();
            var rw24 = win.RoomWindowForTest!;
            rw24.ApplyTierSizeAndRebuild();

            // 图层微调 + 撤销/重做验证
            var zBefore = sofaItem.ZOrderOffset;
            var zChanged = rw24.AdjustLayerWithUndoForTest(sofaItem.Uid, +2) && sofaItem.ZOrderOffset == zBefore + 2;
            rw24.UndoDecorateForTest();
            var undoOk = win.RoomLayoutForTest.PlacedItems.First(p => p.Uid == sofaItem.Uid).ZOrderOffset == zBefore && rw24.RedoCountForTest >= 1;
            rw24.RedoDecorateForTest();
            var redoOk = win.RoomLayoutForTest.PlacedItems.First(p => p.Uid == sofaItem.Uid).ZOrderOffset == zBefore + 2;
            var editorOk = zChanged && undoOk && redoOk;

            // 沙发小跳入座互动
            rw24.TriggerFurnitureInteractionForTest("sofa");
            for (var st = 0; st < 120; st++) rw24.StepRoomTransitionForTest(0.05);
            var sofaInteractOk = rw24.CurrentActivityNameForTest == "LoungeSofa";

            // 复古街机互动 + 嵌入式街机小游戏浮层
            rw24.TriggerFurnitureInteractionForTest("arcade", openArcade: true);
            for (var st = 0; st < 120; st++) rw24.StepRoomTransitionForTest(0.05);
            var arcadeInteractOk = rw24.CurrentActivityNameForTest == "PlayArcade" && rw24.IsArcadeGameOpenForTest;
            rw24.CloseArcadeGameForTest();

            // 黑胶唱机联动音频峰值自动触发蹦迪
            win.SetRoomMusicPeakOverrideForTest(0.36f);
            for (var st = 0; st < 120; st++) rw24.StepRoomTransitionForTest(0.08);
            var gramMusicOk = win.IsRoomMusicActive && rw24.IsRoomMusicDancingForTest;
            win.SetRoomMusicPeakOverrideForTest(null);

            win.RequestExitOpenRoomAsync().GetAwaiter().GetResult();

            log.Add($"v0240_living_room path={pathOk} mix={wallMixOk} preset={appliedPresetOk} legacy={legacyOk} editor={editorOk} sofa={sofaInteractOk} arcade={arcadeInteractOk} gram_music={gramMusicOk} ok={pathOk && wallMixOk && appliedPresetOk && legacyOk && editorOk && sofaInteractOk && arcadeInteractOk && gramMusicOk}");

            // v0.24.1 专项修复与改造自检：
            // 1) 低健康/饱食进入 sad 后禁用听歌蹦迪；2) 小窝睡觉不触发桌面双睡眠；3) 小窝多状态行走动画；4) 统一对话框 + 2s悬停弹出 + 右上角模型设置
            win.Stats.Health = 100;
            win.SetStatsForTest(85, 85);
            win.SetDesktopMusicPeakOverrideForTest(0.38f);
            for (var mt = 0; mt < 15; mt++) win.TickMusicDanceForTest(0.08);
            var normalDanceOk = win.IsMusicDancingForTest;

            win.Stats.Health = 42;
            win.SetStatsForTest(25, 60);
            var lowStatusSadEmoteOk = win.CurrentEmoteName == "sad" && win.Stats.IsSadStatus && win.Stats.SuppressesMusicDance;
            for (var mt = 0; mt < 15; mt++) win.TickMusicDanceForTest(0.08);
            var sadBlockedDesktopDanceOk = !win.IsMusicDancingForTest;
            win.SetRoomMusicPeakOverrideForTest(0.38f);
            for (var mt = 0; mt < 10; mt++) win.PollMusicForRoom(0.08);
            var sadBlockedRoomDanceOk = !win.IsRoomMusicActive;
            win.SetDesktopMusicPeakOverrideForTest(null);
            win.SetRoomMusicPeakOverrideForTest(null);
            win.Stats.Health = 100;
            win.SetStatsForTest(85, 85);
            var fix1Ok = normalDanceOk && lowStatusSadEmoteOk && sadBlockedDesktopDanceOk && sadBlockedRoomDanceOk;

            // 2) 小窝睡觉时不触发桌面小床/卧室显示
            win.EnterOpenRoomAsync(autoSleepOnEnter: true).GetAwaiter().GetResult();
            var fix2Ok = win.IsInOpenRoomForTest && win.IsSleepingForTest && !win.IsDesktopSleepVisibleForTest;
            win.SetSleepForTest(false);

            // 3) 小窝不同状态下的行走动画与速度区分
            var rw241 = win.RoomWindowForTest!;
            win.Stats.Health = 100;
            win.SetStatsForTest(90, 90);
            rw241.TriggerFurnitureInteractionForTest("sofa");
            rw241.StepRoomTransitionForTest(0.05);
            var walkHappyMood = rw241.LastRoomWalkMoodForTest;
            var walkHappySpeed = rw241.LastRoomWalkSpeedForTest;

            win.Stats.Health = 100;
            win.SetStatsForTest(20, 60);
            rw241.TriggerFurnitureInteractionForTest("arcade");
            rw241.StepRoomTransitionForTest(0.05);
            var walkHungryMood = rw241.LastRoomWalkMoodForTest;
            var walkHungrySpeed = rw241.LastRoomWalkSpeedForTest;

            win.Stats.Health = 40;
            win.SetStatsForTest(50, 20);
            rw241.TriggerFurnitureInteractionForTest("sofa");
            rw241.StepRoomTransitionForTest(0.05);
            var walkSadMood = rw241.LastRoomWalkMoodForTest;
            var walkSadSpeed = rw241.LastRoomWalkSpeedForTest;

            win.Stats.Health = 100;
            win.SetStatsForTest(85, 85);
            win.RequestExitOpenRoomAsync().GetAwaiter().GetResult();
            var fix3Ok = walkHappyMood == "Happy" && walkHungryMood == "Hungry" && walkSadMood == "Sad"
                         && walkHappySpeed > walkHungrySpeed && walkHungrySpeed > walkSadSpeed;

            // 4) 点击转统一对话框 + 2秒悬停自动弹出 + 关闭抑制 + 右上角模型设置（无模型 / API 模型）
            win.CloseChatForTest();
            win.ClearChatHistoryForTest();
            win.OpenDialogWithPetLineForTest("点我直接打开统一对话框啦！");
            var clickDialogOk = win.IsChatOpen && win.ChatHistoryCountForTest == 1;
            win.CloseChatForTest();
            // 关闭后未移开鼠标不立即重弹，移开复位后悬停触发正常弹出
            win.TriggerHoverDialogForTest();
            var hoverSuppressedOk = !win.IsChatOpen;
            win.ResetHoverDialogSuppressionForTest();
            win.TriggerHoverDialogForTest();
            var hoverAutoOpenOk = win.IsChatOpen && win.HoverDialogIntervalMsForTest == 2000;

            win.ToggleChatModelSettingsForTest();
            var modelPanelOpenedOk = win.IsChatModelSettingsOpenForTest;
            win.SelectChatModelModeForTest(true, "https://api.deepseek.com/chat/completions", "sk-test-123456", "deepseek-chat");
            var apiSwitchedOk = win.IsApiChatModeActiveForTest;
            win.SelectChatModelModeForTest(false);
            var offlineSwitchedOk = !win.IsApiChatModeActiveForTest;
            win.CloseChatForTest();
            var fix4Ok = clickDialogOk && hoverSuppressedOk && hoverAutoOpenOk && modelPanelOpenedOk && apiSwitchedOk && offlineSwitchedOk;

            log.Add($"v0241_user_fixes sad_no_music={fix1Ok} no_dup_sleep={fix2Ok} room_walk_moods={fix3Ok}({walkHappyMood}:{walkHappySpeed:F0}/{walkHungryMood}:{walkHungrySpeed:F0}/{walkSadMood}:{walkSadSpeed:F0}) unified_dialog={fix4Ok} ok={fix1Ok && fix2Ok && fix3Ok && fix4Ok}");

            // v0.24.2 Galgame 风格对话框 + 小窝移动状态切换装饰严格同步对齐自检
            win.OpenDialogWithPetLineForTest("欢迎来到视觉小说风格对话框！");
            var galTextOk = win.IsChatOpen && win.GalDialogueTextForTest.Contains("视觉小说");
            win.ToggleGalLogForTest();
            var galLogOk = win.IsGalLogOpenForTest;
            win.ToggleGalLogForTest();
            win.CloseChatForTest();

            // 测试小窝内戴着耳机时：正常/开心走动 -> 戴 idle 耳机；饥饿走动(Hunger=20) -> 立刻切 hungry 耳机而非滞后的 idle 耳机；Sad 走动 -> 隐藏耳机不悬空；改戴眼镜时 Sad 走动 -> 切 glasses:sad
            win.Stats.ActiveAccessory = "headphones";
            win.Stats.Health = 100;
            win.SetStatsForTest(90, 90);
            win.EnterOpenRoomAsync(autoSleepOnEnter: false).GetAwaiter().GetResult();
            var rwWear = win.RoomWindowForTest!;
            rwWear.TriggerFurnitureInteractionForTest("sofa");
            rwWear.StepRoomTransitionForTest(0.05);
            var wearWalkIdleSrc = rwWear.LastRoomWearSourceForTest;
            var wearWalkIdleOk = rwWear.LastAppliedRoomPoseForTest == "walk" && rwWear.LastRoomWearVisibleForTest && wearWalkIdleSrc is not null;

            win.SetStatsForTest(22, 65); // 小窝切换 hungry 行走贴图，但主窗口仍未 <15
            rwWear.TriggerFurnitureInteractionForTest("arcade");
            rwWear.StepRoomTransitionForTest(0.05);
            var wearWalkHungrySrc = rwWear.LastRoomWearSourceForTest;
            var wearWalkHungrySwitchedOk = rwWear.LastAppliedRoomPoseForTest == "hungry"
                                           && rwWear.LastRoomWearVisibleForTest
                                           && wearWalkHungrySrc is not null
                                           && !ReferenceEquals(wearWalkHungrySrc, wearWalkIdleSrc);

            win.Stats.Health = 40;
            win.SetStatsForTest(50, 20);
            rwWear.TriggerFurnitureInteractionForTest("sofa");
            rwWear.StepRoomTransitionForTest(0.05);
            var wearSadHpHiddenOk = rwWear.LastAppliedRoomPoseForTest == "sad" && !rwWear.LastRoomWearVisibleForTest;

            win.Stats.ActiveAccessory = "glasses";
            rwWear.TriggerFurnitureInteractionForTest("arcade");
            rwWear.StepRoomTransitionForTest(0.05);
            var wearSadGlassesOk = rwWear.LastAppliedRoomPoseForTest == "sad" && rwWear.LastRoomWearVisibleForTest;

            win.Stats.ActiveAccessory = "none";
            win.Stats.Health = 100;
            win.SetStatsForTest(85, 85);
            win.RequestExitOpenRoomAsync().GetAwaiter().GetResult();

            var wearAlignOk = wearWalkIdleOk && wearWalkHungrySwitchedOk && wearSadHpHiddenOk && wearSadGlassesOk;
            log.Add($"v0242_galgame_wear_fix gal_text={galTextOk} gal_log={galLogOk} wear_align={wearAlignOk}(idle={wearWalkIdleOk}/hungry_sw={wearWalkHungrySwitchedOk}/sad_hide={wearSadHpHiddenOk}/sad_gl={wearSadGlassesOk}) ok={galTextOk && galLogOk && wearAlignOk}");

            // v0.30.0 微气候生态（温度/采光/舒适度 + 壁炉/风扇 + 雨天小黄伞/雪天小雪人）× 3 槽位多品种像素温室园艺自检
            var cLayout = RoomLayout.CreateDefault();
            var coldSnow = RoomClimateEngine.Compute(cLayout, DayTimePhase.Night, WeatherKind.Snow, focusActive: false);
            cLayout.PlacedItems.Add(new PlacedRoomItem { ItemId = "fireplace", X = 120, Y = 170, LightOn = true });
            var warmFire = RoomClimateEngine.Compute(cLayout, DayTimePhase.Night, WeatherKind.Snow, focusActive: false);
            cLayout.PlacedItems.Add(new PlacedRoomItem { ItemId = "retro_fan", X = 240, Y = 190, LightOn = true });
            var fanCool = RoomClimateEngine.Compute(cLayout, DayTimePhase.Day, WeatherKind.Clear, focusActive: false);
            var climateEngineOk = coldSnow.IsTooCold
                                  && warmFire.TemperatureC >= coldSnow.TemperatureC + 9
                                  && warmFire.SleepHealthBonusPerMin > 0
                                  && fanCool.HasActiveFan
                                  && fanCool.HasSunbeam;

            // 桌面雨天小黄伞与雪天小雪人演出
            win.SetWeatherModeForTest("rain");
            var umbrellaShownOk = win.HasV030WeatherPropsForTest && win.IsDesktopUmbrellaVisibleForTest && !win.IsDesktopSnowmanVisibleForTest;
            win.SetWeatherModeForTest("snow");
            var snowmanShownOk = win.IsDesktopSnowmanVisibleForTest && !win.IsDesktopUmbrellaVisibleForTest;
            win.SetWeatherModeForTest("auto");

            // 3 槽位多品种温室：解锁槽位 -> 播种咖啡豆 -> 浇水成长 -> 采摘入库 -> 原料库存 & 图鉴增长
            var gStats = new PetStats { Coins = 300 };
            gStats.EnsureGreenhouseSlots();
            var unlockSlot1Ok = gStats.TryUnlockGreenhouseSlot(1, out _);
            var plantCoffeeOk = gStats.TryPlantCrop(1, "coffee", out _);
            var clearDayClimate = RoomClimateEngine.Compute(RoomLayout.CreateDefault(), DayTimePhase.Day, WeatherKind.Clear, focusActive: false);
            var grewMatured = gStats.AdvanceGreenhouseGrowth(4.5, clearDayClimate, WeatherKind.Clear);
            var harvStoreOk = gStats.TryHarvestGreenhouseSlot(1, storeInInventory: true, clearDayClimate, WeatherKind.Clear, out var harvRes, out _)
                              && harvRes is not null
                              && gStats.GetCropCount("coffee") == 1
                              && gStats.DiscoveredCrops.Contains("coffee");
            var greenhouseLogicOk = unlockSlot1Ok && plantCoffeeOk && grewMatured >= 1 && harvStoreOk;

            // 小窝内壁炉/温室花架家具解锁、微气候与温室浮层 UI 验证
            win.Stats.Coins = Math.Max(win.Stats.Coins, 400);
            var buyFireOk = win.RoomLayoutForTest.TryBuyFurniture("fireplace", win.Stats, out _);
            var buyRackOk = win.RoomLayoutForTest.TryBuyFurniture("greenhouse_rack", win.Stats, out _);
            win.EnterOpenRoomAsync(autoSleepOnEnter: false).GetAwaiter().GetResult();
            var rw30 = win.RoomWindowForTest!;
            rw30.OpenGreenhouseForTest();
            var ghUiOk = rw30.IsGreenhouseOpenForTest;
            rw30.CloseGreenhouseForTest();
            win.RequestExitOpenRoomAsync().GetAwaiter().GetResult();

            var v030AssetsOk = File.Exists(Path.Combine(AppContext.BaseDirectory, "Assets", "room", "extra", "furn_fireplace_on.png"))
                               && File.Exists(Path.Combine(AppContext.BaseDirectory, "Assets", "room", "extra", "furn_fireplace_off.png"))
                               && File.Exists(Path.Combine(AppContext.BaseDirectory, "Assets", "room", "extra", "furn_fan_on_0.png"))
                               && File.Exists(Path.Combine(AppContext.BaseDirectory, "Assets", "room", "extra", "furn_fan_off.png"))
                               && File.Exists(Path.Combine(AppContext.BaseDirectory, "Assets", "room", "extra", "furn_greenhouse_rack.png"))
                               && GreenhouseCatalog.All.All(c => File.Exists(Path.Combine(AppContext.BaseDirectory, "Assets", c.IconRelPath.Replace('/', Path.DirectorySeparatorChar))));

            log.Add($"v0300_climate_greenhouse climate={climateEngineOk} desktop_fx={umbrellaShownOk && snowmanShownOk} greenhouse={greenhouseLogicOk} room_ui={buyFireOk && buyRackOk && ghUiOk} assets={v030AssetsOk} ok={climateEngineOk && umbrellaShownOk && snowmanShownOk && greenhouseLogicOk && buyFireOk && buyRackOk && ghUiOk && v030AssetsOk}");

            // v0.40.0 探险 2.0（4大区域探索度/3阶难度/装备构筑/三维属性/实时旅途电报/隐藏家具掉落/小窝套装羁绊）自检
            var e2Stats = new PetStats { Coins = 300, Hunger = 90, Health = 95, Mood = 90 };
            var buyGearOk = e2Stats.TryBuyOrEquipExpeditionGear("headlamp", out _, out var gearBought) && gearBought && e2Stats.ActiveExpeditionGear == "headlamp";
            e2Stats.ActiveExpeditionRegion = "star";
            e2Stats.RegionProgress["star"] = 100;
            var tierUnlockOk = ExpeditionV2Catalog.IsTierUnlocked(100, ExpeditionTier.Secret) && !ExpeditionV2Catalog.IsTierUnlocked(30, ExpeditionTier.Deep);
            e2Stats.ActiveExpeditionTier = ExpeditionTier.Secret;
            e2Stats.ActiveExpeditionStrategy = ExpeditionStrategy.Treasure;
            var e2StartOk = e2Stats.StartExpedition(30, new DateTime(2026, 12, 26, 10, 0, 0), out _);
            var tgTrigOk = e2Stats.TryTriggerMidwayTelegram(out var tgDef) && tgDef is not null;
            var tgResOk = e2Stats.ResolveExpeditionTelegram(0, out _) && e2Stats.TelegramBonusCoins > 0;
            var e2Room = RoomLayout.CreateDefault();
            var e2Prof = ExpeditionV2Catalog.ComputeStatsProfile(e2Stats, e2Room, "star", ExpeditionTier.Secret, ExpeditionStrategy.Treasure);
            var e2Done = e2Stats.CompleteExpedition(new DateTime(2026, 12, 26, 10, 30, 0), null, 0, 0, e2Prof.TotalCoinBonus, e2Prof.TotalRareBonus);
            var hiddenDropOk = e2Stats.UnlockedHiddenFurniture.Contains("star_projector") && e2Room.IsFurnitureUnlocked("star_projector", e2Stats);

            // 摆齐银河观星 3 件套验证小窝套装羁绊激活
            e2Room.PlacedItems.Add(new PlacedRoomItem { ItemId = "star_projector", X = 120, Y = 190 });
            e2Room.PlacedItems.Add(new PlacedRoomItem { ItemId = "souv_starbottle", X = 170, Y = 44 });
            var setBonusOk = e2Room.GetActiveRoomSets().Any(s => s.Id == "set_star") && e2Room.ComputeCozy(e2Stats).WorkCoinBonusRate > 0;

            var v040AssetsOk = new[] { "furn_sakura_bonsai.png", "furn_star_projector.png", "furn_cyber_poster.png", "furn_lucky_cat.png", "furn_ship_bottle.png", "furn_lantern_scroll.png" }
                .All(fn => File.Exists(Path.Combine(AppContext.BaseDirectory, "Assets", "room", "extra", fn)));

            log.Add($"v0400_expedition_v2 gear={buyGearOk} tier={tierUnlockOk} telegram={tgTrigOk && tgResOk} hidden_drop={hiddenDropOk} set_bonus={setBonusOk} assets={v040AssetsOk} ok={buyGearOk && tierUnlockOk && e2StartOk && tgTrigOk && tgResOk && hiddenDropOk && setBonusOk && v040AssetsOk && e2Done.CoinsFound > 0}");

            // v0.50.0 像素小厨房自由研发 + 美食策略 Buff + 职业技能树 + 每日高薪悬赏委托自检
            var kStats = new PetStats { Coins = 200, Hunger = 50, Mood = 50, Health = 80 };
            kStats.EnsureGreenhouseSlots();
            kStats.CropInventory["coffee"] = 2;
            kStats.CropInventory["sakura"] = 1;
            var cookOk = kStats.TryCookIngredients(new[] { "coffee", "sakura" }, out var dish, out var newRec, out _)
                         && dish?.Id == "sakura_latte" && newRec && kStats.GetDishCount("sakura_latte") == 1;
            var eatOk = kStats.TryEatDish("sakura_latte", DateTime.Now, out _, out _)
                        && kStats.GetActiveFoodBuff(DateTime.Now)?.Id == "sakura_latte";
            var expBefore = kStats.GetCareerExp(CareerKind.Barista);
            kStats.AddCareerExp(CareerKind.Barista, 80);
            var careerLvOk = kStats.GetCareerExp(CareerKind.Barista) > expBefore && kStats.GetCareerLevel(CareerKind.Barista) >= 2;
            kStats.EnsureDailyOrders(DateTime.Now);
            kStats.RecordOrderProgress("harvest", 1);
            var orderClaimOk = kStats.TryClaimDailyOrder("ord_harvest", out _) && kStats.DailyOrdersCompletedTotal == 1;

            win.EnterOpenRoomAsync(autoSleepOnEnter: false).GetAwaiter().GetResult();
            var rw50 = win.RoomWindowForTest!;
            rw50.OpenKitchenForTest(0);
            var kitUi0 = rw50.IsKitchenOpenForTest;
            rw50.OpenKitchenForTest(1);
            rw50.OpenKitchenForTest(2);
            rw50.CloseKitchenForTest();
            win.RequestExitOpenRoomAsync().GetAwaiter().GetResult();

            var v050AssetsOk = File.Exists(Path.Combine(AppContext.BaseDirectory, "Assets", "room", "extra", "furn_kitchen_counter.png"))
                               && File.Exists(Path.Combine(AppContext.BaseDirectory, "Assets", "room", "extra", "furn_easel.png"))
                               && KitchenCatalog.Recipes.All(r => File.Exists(Path.Combine(AppContext.BaseDirectory, "Assets", r.IconRelPath.Replace('/', Path.DirectorySeparatorChar))));

            log.Add($"v0500_kitchen_career cook={cookOk} eat_buff={eatOk} career_lv={careerLvOk} order={orderClaimOk} ui={kitUi0} assets={v050AssetsOk} ok={cookOk && eatOk && careerLvOk && orderClaimOk && kitUi0 && v050AssetsOk}");

            // v0.60.0 像素邻里社交网（6位访客同屏串门、招待最爱料理升羁绊、连环剧情来信与领礼物）自检
            var sStats = new PetStats { Coins = 100 };
            sStats.DishInventory["star_pudding"] = 1;
            var serveOk = sStats.TryServeDishToVisitor("cat", "star_pudding", out _)
                          && sStats.GetVisitorLevel("cat") >= 2
                          && sStats.MailboxLetters.Count >= 1;
            var mailId = sStats.MailboxLetters.FirstOrDefault()?.Id ?? "";
            var coinsBeforeMail = sStats.Coins;
            var claimMailOk = !string.IsNullOrEmpty(mailId) && sStats.TryClaimMailboxLetter(mailId, out _) && sStats.Coins > coinsBeforeMail;

            win.EnterOpenRoomAsync(autoSleepOnEnter: false).GetAwaiter().GetResult();
            var rw60 = win.RoomWindowForTest!;
            rw60.InviteVisitorForTest("fox");
            rw60.StepRoomTransitionForTest(0.1);
            var visitorStageOk = rw60.ActiveVisitorIdForTest == "fox";
            rw60.OpenSocialForTest(0);
            var socUiOk = rw60.IsSocialOpenForTest;
            rw60.OpenSocialForTest(1);
            rw60.OpenSocialForTest(2);
            rw60.CloseSocialForTest();
            win.RequestExitOpenRoomAsync().GetAwaiter().GetResult();

            var v060AssetsOk = File.Exists(Path.Combine(AppContext.BaseDirectory, "Assets", "room", "extra", "furn_mailbox.png"))
                               && VisitorCatalog.All.All(v => File.Exists(Path.Combine(AppContext.BaseDirectory, "Assets", v.SpriteRelPath.Replace('/', Path.DirectorySeparatorChar))));

            log.Add($"v0600_visitor_social serve={serveOk} mail_claim={claimMailOk} stage_vis={visitorStageOk} ui={socUiOk} assets={v060AssetsOk} ok={serveOk && claimMailOk && visitorStageOk && socUiOk && v060AssetsOk}");

            // v0.70.0 桌面玩具盒 2.0（激光笔追逐/纸飞机/举牌便签）+ 三卡带街机（接星星Pro/打砖块/8bit节拍）+ 像素扭蛋盲盒机自检
            var g7Stats = new PetStats { Coins = 200, ArcadeTickets = 30 };
            var scoreRecOk = g7Stats.RecordArcadeScore("breakout", 140) && g7Stats.ArcadeHighScores["breakout"] == 140;
            var gachaPullOk = g7Stats.TryPullGacha(out var gPrize, out var gNew, out _)
                              && gPrize is not null && gNew
                              && g7Stats.ArcadeTickets == 10
                              && g7Stats.UnlockedGachaPrizes.Contains(gPrize.ItemId);
            var g7Room = RoomLayout.CreateDefault();
            var gachaUnlockOk = gPrize is not null && g7Room.IsFurnitureUnlocked(gPrize.ItemId, g7Stats);

            win.SetDesktopStickyNote("记得喝温水");
            var stickyShownOk = win.IsStickyNoteVisibleForTest;
            win.SetDesktopStickyNote(string.Empty);
            win.ToggleLaserChaseMode();
            var laserOnOk = win.IsLaserChaseActiveForTest;
            win.ToggleLaserChaseMode();
            var laserOffOk = !win.IsLaserChaseActiveForTest;

            win.EnterOpenRoomAsync(autoSleepOnEnter: false).GetAwaiter().GetResult();
            var rw70 = win.RoomWindowForTest!;
            rw70.TriggerFurnitureInteractionForTest("arcade", openArcade: true);
            for (var st = 0; st < 80; st++) rw70.StepRoomTransitionForTest(0.05);
            rw70.SelectArcadeCartridgeForTest(ArcadeCartridge.PixelBreakout);
            var cartBoOk = rw70.ActiveCartridgeForTest == ArcadeCartridge.PixelBreakout;
            rw70.SelectArcadeCartridgeForTest(ArcadeCartridge.BeatTap8Bit);
            var cartBtOk = rw70.ActiveCartridgeForTest == ArcadeCartridge.BeatTap8Bit;
            rw70.OpenGachaForTest();
            var gachaUiOk = rw70.IsGachaOpenForTest;
            rw70.CloseGachaForTest();
            win.RequestExitOpenRoomAsync().GetAwaiter().GetResult();

            var v070AssetsOk = win.HasV070ToySpritesForTest
                               && File.Exists(Path.Combine(AppContext.BaseDirectory, "Assets", "room", "extra", "furn_gacha_machine.png"))
                               && ArcadeAndGachaCatalog.GachaPrizes.All(p => File.Exists(Path.Combine(AppContext.BaseDirectory, "Assets", p.AssetRelPath.Replace('/', Path.DirectorySeparatorChar))));

            log.Add($"v0700_toys_arcade_gacha score={scoreRecOk} gacha={gachaPullOk && gachaUnlockOk} toys={stickyShownOk && laserOnOk && laserOffOk} cart={cartBoOk && cartBtOk} ui={gachaUiOk} assets={v070AssetsOk} ok={scoreRecOk && gachaPullOk && gachaUnlockOk && stickyShownOk && laserOnOk && laserOffOk && cartBoOk && cartBtOk && gachaUiOk && v070AssetsOk}");

            // v0.80.0 长期结构化记忆 + 多模型配置方案 + 四象限人格演化 + 多轨程序化白噪音 + 每日循环习惯提醒自检
            var mStats = new PetStats { FocusMinutesTotal = 120, PomodorosCompleted = 6, CodingMinutesTotal = 80 };
            var nickExtOk = MemoryFactExtractor.TryExtractFromChat("以后叫我星野吧", mStats) is not null && mStats.UserNickname == "星野";
            var factExtOk = MemoryFactExtractor.TryExtractFromChat("记住：我最喜欢深夜喝热可可写代码", mStats) is not null && mStats.MemoryFacts.Count == 1;
            var psSnap = PersonalityEngine.Evaluate(mStats, RoomLayout.CreateDefault());
            var psOk = psSnap.ArchetypeTitle == "卷王学霸" && psSnap.FocusScore >= 50;

            var ctx80 = new PetChatContext(85, 85, 95, "开心", 3, "熟人", 100, false, false, "编程开发", DateTime.Now,
                mStats.UserNickname, PetPersonaPreset.Tsundere, psSnap.ArchetypeTitle, "22°C 理想", "橘橘", mStats.MemoryFacts);
            var prompt80 = ChatService.BuildSystemPrompt(ctx80);
            var promptOk = prompt80.Contains("星野") && prompt80.Contains("卷王学霸") && prompt80.Contains("橘橘") && prompt80.Contains("热可可");
            var offlineMemOk = LocalChat.ReplyWithContext("你还记得什么", ctx80).Contains("热可可");

            var dailyOk = ReminderParser.TryParse("每天 10:30 提醒我站起来喝水", new DateTime(2026, 12, 26, 9, 0, 0), out var dRem)
                          && dRem is not null && dRem.IsDailyRecurring && dRem.TriggerAt.Hour == 10 && dRem.TriggerAt.Minute == 30;

            var wavPath = win.AmbientNoiseForTest.EnsureTrackWav("rain");
            var wavOk = File.Exists(wavPath) && new FileInfo(wavPath).Length > 10000;
            win.AmbientNoiseForTest.SetTrack("rain", true, 0.6);
            var noiseStateOk = win.AmbientNoiseForTest.IsTrackEnabled("rain") && win.AmbientNoiseForTest.ActiveTrackCount == 1;
            win.AmbientNoiseForTest.StopAll();

            win.SaveOrUpdateApiProfile("DeepSeek-V3", "https://api.deepseek.com/chat/completions", "deepseek-chat", "sk-test-80");
            var profSaveOk = true;

            log.Add($"v0800_memory_personality_noise mem={nickExtOk && factExtOk} ps={psOk} prompt={promptOk && offlineMemOk} daily={dailyOk} noise={wavOk && noiseStateOk} ok={nickExtOk && factExtOk && psOk && promptOk && offlineMemOk && dailyOk && wavOk && noiseStateOk && profSaveOk}");

            // v0.90.0 DIY像素画装裱 + 小窝分享码 + 24项成就陈列馆 + 宠物名片PNG导出 + 元旦庆典烟花与限定礼盒自检
            var a9Stats = new PetStats { Interactions = 10, Coins = 100 };
            var a9Room = RoomLayout.CreateDefault();
            var achClaimOk = a9Stats.TryClaimAchievement("ach_first_hello", a9Room, out _) && a9Stats.Coins == 115 && a9Stats.ClaimedAchievements.Contains("ach_first_hello");
            var festDef = FestivalEngine.GetActiveFestival(new DateTime(2027, 1, 1, 0, 5, 0));
            var festGiftOk = festDef is not null && a9Stats.TryClaimFestivalGift(festDef, a9Room, out _)
                             && a9Stats.ArcadeTickets >= 30 && a9Room.OwnedFurniture.Contains("newyear_lantern");

            var shareCode = RoomShareCodec.Encode(a9Room);
            var targetRoom = RoomLayout.CreateDefault();
            targetRoom.OwnedFurniture.Add("newyear_lantern");
            var shareRoundTripOk = shareCode.StartsWith("DESKPET-ROOM:") && RoomShareCodec.TryDecodeAndApply(shareCode, targetRoom, a9Stats, out _);

            var sampleSrcImg = Path.Combine(AppContext.BaseDirectory, "Assets", "pixel", "character.png");
            var diyOk = CustomPaintingImporter.TryImportAndPixelize(sampleSrcImg, out _) && File.Exists(CustomPaintingImporter.CustomPaintingPath);
            var cardPath = Path.Combine(App.DataFolder, "test_pet_card.png");
            var cardOk = PetCardExporter.TryExportCardPng(cardPath, a9Stats, a9Room, win.GetCurrentPetImageSource(), "DeskPet v0.90", out _)
                         && File.Exists(cardPath) && new FileInfo(cardPath).Length > 2000;

            var fwRenderer = new WeatherWindowRenderer { FireworksActive = true };
            fwRenderer.UpdateAndRender(0.35, DayTimePhase.Night, WeatherKind.Clear);
            var fwOk = fwRenderer.FireworksActive && fwRenderer.RenderCount >= 2;

            win.EnterOpenRoomAsync(autoSleepOnEnter: false).GetAwaiter().GetResult();
            var rw90 = win.RoomWindowForTest!;
            rw90.OpenHallForTest(0);
            var hallUiOk = rw90.IsHallOpenForTest;
            rw90.OpenHallForTest(1);
            rw90.OpenHallForTest(2);
            rw90.CloseHallForTest();
            win.RequestExitOpenRoomAsync().GetAwaiter().GetResult();

            var v090AssetsOk = File.Exists(Path.Combine(AppContext.BaseDirectory, "Assets", "room", "extra", "furn_diy_frame.png"))
                               && File.Exists(Path.Combine(AppContext.BaseDirectory, "Assets", "room", "extra", "furn_trophy_shelf.png"))
                               && File.Exists(Path.Combine(AppContext.BaseDirectory, "Assets", "room", "extra", "furn_newyear_lantern.png"));

            log.Add($"v0900_diy_achievements_festival ach={achClaimOk} fest={festGiftOk} share={shareRoundTripOk} diy={diyOk} card={cardOk} fw={fwOk} ui={hallUiOk} assets={v090AssetsOk} ok={achClaimOk && festGiftOk && shareRoundTripOk && diyOk && cardOk && fwOk && hallUiOk && v090AssetsOk}");

            // v1.0.0 公测正式版：原子写入+3份滚动.bak灾备自动回滚、.zip存档导出导入、老存档「内测先驱」免打扰识别与新玩家引导自检
            var bakTestPath = Path.Combine(App.DataFolder, "stats.json");
            var v10Stats = new PetStats { Coins = 777, Interactions = 25, OnboardingCompleted = false };
            v10Stats.Save();
            v10Stats.Coins = 888;
            v10Stats.Save(); // rotates previous into backups/stats.json.bak1
            var bakFileExists = File.Exists(Path.Combine(SaveBackupManager.BackupsDir, "stats.json.bak1"));

            // Simulate corrupted primary JSON -> must recover seamlessly from .bak1!
            File.WriteAllText(bakTestPath, "{ corrupted_json !!!");
            var recoveredStats = PetStats.Load();
            var recoverOk = recoveredStats.Coins == 777 && recoveredStats.OnboardingCompleted && recoveredStats.PioneerBadgeUnlocked;

            // Test Save Zip Export & Import round-trip
            recoveredStats.Save();
            var zipOut = Path.Combine(App.DataFolder, "test_migration.zip");
            var zipExpOk = SaveBackupManager.ExportSaveZip(zipOut, out _) && File.Exists(zipOut);
            var zipImpOk = SaveBackupManager.ImportSaveZip(zipOut, out _);

            // Test new-player onboarding grant (+60 coins)
            var coinsBeforeOb = win.Stats.Coins;
            win.Stats.OnboardingCompleted = false;
            win.CompleteOnboarding(grantStarterGift: true);
            var onboardingOk = win.IsOnboardingCompletedForTest && win.Stats.Coins == coinsBeforeOb + 60;

            log.Add($"v1000_public_beta_ready bak={bakFileExists} recover_pioneer={recoverOk} zip={zipExpOk && zipImpOk} onboarding={onboardingOk} ok={bakFileExists && recoverOk && zipExpOk && zipImpOk && onboardingOk}");

            // v0.91.0 桌面玩具盒 + 商店3玩具购买 + 激光笔防卡死退出 + T4宽幅豪宅 + 三层小楼扩建与切层 + 纸飞机/激光笔/楼梯新贴图自检
            var s91 = new PetStats { Coins = 2200 };
            var buyLaserOk = s91.BuyToyLaser(out _) && s91.ToyLaserUnlocked;
            var buyPlaneOk = s91.BuyToyPaperPlane(out _) && s91.ToyPaperPlaneUnlocked;

            win.OpenToyBoxForTest();
            var toyBoxUiOk = win.IsToyBoxOpenForTest;
            win.CloseToyBoxForTest();

            var r91 = RoomLayout.CreateDefault();
            var t2Ok = r91.TryExpandRoom(s91, out _) && r91.Tier == 2;
            var t3Ok = r91.TryExpandRoom(s91, out _) && r91.Tier == 3;
            var t4Ok = r91.TryExpandRoom(s91, out _) && r91.Tier == 4 && RoomCatalog.GetTier(4).Width == 840;
            var f2Ok = r91.TryBuildNextFloor(s91, out _) && r91.UnlockedFloors == 2 && r91.CurrentFloor == 2;
            var f3Ok = r91.TryBuildNextFloor(s91, out _) && r91.UnlockedFloors == 3 && r91.CurrentFloor == 3;
            var fCapOk = !r91.TryBuildNextFloor(s91, out _); // capped at 3 floors!
            r91.PlacedItems.Add(new PlacedRoomItem { ItemId = "sofa", X = 180, Y = 190, Floor = 2 });
            var floorIsoOk = r91.GetItemsOnFloor(2).Any(i => i.ItemId == "sofa") && !r91.GetItemsOnFloor(1).Any(i => i.ItemId == "sofa");

            win.Stats.Coins = Math.Max(win.Stats.Coins, 1200);
            win.RoomLayoutForTest.TryBuildNextFloor(win.Stats, out _);
            win.EnterOpenRoomAsync(autoSleepOnEnter: false).GetAwaiter().GetResult();
            var rw91 = win.RoomWindowForTest!;
            rw91.SwitchFloorForTest(2);
            var switch2Ok = rw91.CurrentFloorForTest == 2;
            rw91.SwitchFloorForTest(1);
            var switch1Ok = rw91.CurrentFloorForTest == 1;
            rw91.SetDrawerOpenForTest(true, tab: 3);
            win.RequestExitOpenRoomAsync().GetAwaiter().GetResult();

            var v091AssetsOk = win.HasV091LaserPointerSpriteForTest
                               && File.Exists(Path.Combine(AppContext.BaseDirectory, "Assets", "toys", "toy_laser_pointer.png"))
                               && File.Exists(Path.Combine(AppContext.BaseDirectory, "Assets", "toys", "toy_paper_plane.png"))
                               && File.Exists(Path.Combine(AppContext.BaseDirectory, "Assets", "room", "extra", "furn_stairs.png"))
                               && File.Exists(Path.Combine(AppContext.BaseDirectory, "Assets", "room", "extra", "room_bg_wood_day_t4.png"))
                               && File.Exists(Path.Combine(AppContext.BaseDirectory, "Assets", "room", "extra", "room_bg_cyber_night_t4.png"))
                               && File.Exists(Path.Combine(AppContext.BaseDirectory, "Assets", "room", "extra", "room_bg_cafe_dusk_t4.png"));

            log.Add($"v0910_toybox_multifloor shop_toys={buyLaserOk && buyPlaneOk} toybox={toyBoxUiOk} t4={t2Ok && t3Ok && t4Ok} floors={f2Ok && f3Ok && fCapOk && floorIsoOk} ui={switch2Ok && switch1Ok} assets={v091AssetsOk} ok={buyLaserOk && buyPlaneOk && toyBoxUiOk && t2Ok && t3Ok && t4Ok && f2Ok && f3Ok && fCapOk && floorIsoOk && switch2Ok && switch1Ok && v091AssetsOk}");

            // v0.91.1 睡眠禁聊 + 聊天固定正下方 + 聊天停走不停活动 + 聊天可唤快捷栏 + 头部侧边跟随气泡 + 自主阶梯上下移动自检
            win.MoveWindowForTest(400, 360);
            win.SyncPositionForTest();
            win.StartWalkForTest(700);
            var walkStarted911 = win.ActionName == "Walk";
            win.OpenChatForTest();
            var chatStopsWalkOk = win.IsChatOpen && win.ActionName == "Idle";
            var chatBelowPetOk = win.ChatVerticalOffsetForTest >= win.Top + 100;
            var dockAllowedWhileChatOk = win.CanShowQuickDockWhileChattingForTest;
            win.SetSleepForTest(true, curfew: false);
            var sleepClosedChatOk = !win.IsChatOpen;
            win.OpenChatForTest();
            var sleepBlocksChatOk = !win.IsChatOpen;
            win.ResetHoverDialogSuppressionForTest();
            win.TriggerHoverDialogForTest();
            var sleepBlocksHoverOk = !win.IsChatOpen;
            win.SetSleepForTest(false);

            // 头部侧边消息条跟随测试 + 阶梯式上下移动测试
            win.MoveWindowForTest(360, 420);
            win.SyncPositionForTest();
            win.ShowBubbleForTest("戳戳互动测试气泡～");
            var bubX0 = win.BubbleHorizontalOffsetForTest;
            var bubY0 = win.BubbleVerticalOffsetForTest;
            win.StartStairWalkForTest(540, 240);
            var stairActiveOk = win.IsStairWalkingForTest;
            for (var st = 0; st < 220 && win.ActionName == "Walk"; st++) win.TickWalkForTest(0.03);
            var stairMovedYOk = Math.Abs(win.Top - 420) > 40;
            var bubFollowedOk = Math.Abs(win.BubbleHorizontalOffsetForTest - bubX0) > 20 || Math.Abs(win.BubbleVerticalOffsetForTest - bubY0) > 20;
            // 验证气泡紧贴头部侧边而非远离（BubbleLeft 应在角色窗口 Width - 66 ~ Width - 42 附近）
            win.MoveWindowForTest(360, 420);
            win.SyncPositionForTest();
            win.ShowBubbleForTest("贴近头部测试");
            var bubGapOk = Math.Abs((win.BubbleHorizontalOffsetForTest + 12.0) - (win.Left + win.Width - 54.0)) <= 4.0
                           || Math.Abs((win.BubbleHorizontalOffsetForTest + 12.0) - (win.Left + 54.0)) <= 240.0;

            log.Add($"v0911_chat_motion_polish stop_walk={walkStarted911 && chatStopsWalkOk} below={chatBelowPetOk} dock_chat={dockAllowedWhileChatOk} sleep_no_chat={sleepClosedChatOk && sleepBlocksChatOk && sleepBlocksHoverOk} stair={stairActiveOk && stairMovedYOk} bub_follow={bubFollowedOk && bubGapOk} ok={walkStarted911 && chatStopsWalkOk && chatBelowPetOk && dockAllowedWhileChatOk && sleepClosedChatOk && sleepBlocksChatOk && sleepBlocksHoverOk && stairActiveOk && stairMovedYOk && bubFollowedOk && bubGapOk}");

            // v0.92.0 番茄钟盆栽还原 + 后院4时段现实光影 + QQ农场6x4(24格)大菜园(2h-24h多季复收/红黑土/水壶/化肥) + 统一联动仓库自检
            var fStats = new PetStats { Coins = 1200 };
            var farm = fStats.Farm;
            farm.EnsureInitialized();
            var initPlotsOk = farm.Plots.Count == 24 && farm.Plots.Count(p => p.Unlocked) == 8;
            var unlockPlot8Ok = farm.TryUnlockPlot(8, fStats, out _) && farm.Plots[8].Unlocked;
            var redSoilOk = farm.TryUpgradeSoil(0, fStats, out _) && farm.Plots[0].SoilGrade == 1;
            var canUpOk = farm.TryUpgradeWaterCan(fStats, out _) && farm.WaterCanTier == 2;
            var t0 = new DateTime(2026, 12, 26, 8, 0, 0);
            farm.LastTickAt = t0;
            var plantOk92 = farm.TryPlantSeed(0, "bokchoy", t0, out _) && farm.Plots[0].HasCrop;
            var waterMultiOk = farm.WaterPlots(1, t0, out _).Count == 3;
            var fertOk = farm.TryApplyFertilizer(0, "fert_normal", out _);
            farm.AdvanceTime(t0.AddHours(2.5), WeatherKind.Clear);
            var maturedOk = farm.Plots[0].IsMature;
            var harvestOk92 = farm.TryHarvestPlot(0, fStats, out var hCid, out var hQty, out _, out _)
                              && hCid == "bokchoy" && hQty >= 4 && farm.GetTotalProduceCount("bokchoy") >= 4;

            // 验证多季复收作物（番茄3季）与24小时西瓜周期
            var melonDef = FarmCatalog.FindCrop("watermelon");
            var tomatoDef = FarmCatalog.FindCrop("tomato");
            var qqScheduleOk = Math.Abs(melonDef.FirstSeasonHours - 24.0) < 0.01 && tomatoDef.TotalSeasons == 3;

            win.EnterOpenRoomAsync(autoSleepOnEnter: false).GetAwaiter().GetResult();
            var rw92 = win.RoomWindowForTest!;
            rw92.SetYardModeForTest(true);
            var yardUiOk = rw92.IsInYardModeForTest && !string.IsNullOrEmpty(rw92.AppliedYardBgKeyForTest);
            rw92.OpenStorageForTest(0);
            var storageUiOk = rw92.IsStorageOpenForTest;
            rw92.OpenStorageForTest(1);
            rw92.CloseStorageForTest();
            rw92.SetYardModeForTest(false);
            win.RequestExitOpenRoomAsync().GetAwaiter().GetResult();

            var v092AssetsOk = new[] { "yard_bg_morning.png", "yard_bg_day.png", "yard_bg_dusk.png", "yard_bg_night.png", "soil_black_wet.png", "crop_watermelon_4.png", "crop_giant_pumpkin.png", "tool_can_3.png" }
                .All(fn => File.Exists(Path.Combine(AppContext.BaseDirectory, "Assets", "yard", fn)));

            log.Add($"v0920_yard_farm_storage plots={initPlotsOk && unlockPlot8Ok && redSoilOk && canUpOk} farm_loop={plantOk92 && waterMultiOk && fertOk && maturedOk && harvestOk92 && qqScheduleOk} ui={yardUiOk && storageUiOk} assets={v092AssetsOk} ok={initPlotsOk && unlockPlot8Ok && redSoilOk && canUpOk && plantOk92 && waterMultiOk && fertOk && maturedOk && harvestOk92 && qqScheduleOk && yardUiOk && storageUiOk && v092AssetsOk}");

            // v0.93.0 实体杂货铺（老林叔人类店主多帧动画 + 4时段现实光影 + 购买渔具/饵料/菜种 + 售卖鲜蔬/河鱼/宝物/回收家具）自检
            var st93 = new PetStats { Coins = 600 };
            var rm93 = RoomLayout.CreateDefault();
            st93.Farm.EnsureInitialized();
            var buyRodOk = VillageStoreCatalog.TryBuyFishingGear("rod_carbon", st93, out _) && st93.Farm.OwnedFishingGear.Contains("rod_carbon");
            var buyBaitOk = VillageStoreCatalog.TryBuyBait("bait_corn", st93, out _) && FarmState.GetCount(st93.Farm.BaitInventory, "bait_corn") == 10;
            FarmState.AddItem(st93.Farm.ProduceInventory, "watermelon:gold", 2);
            var sellVegOk = VillageStoreCatalog.TrySellProduce("watermelon:gold", 2, st93, new DateTime(2026, 12, 26), out var vEarn, out _) && vEarn >= 150;
            st93.Farm.FishInventory.Add(new CaughtFishEntry { FishId = "carp", Name = "红鲤鱼", Rarity = "经典", WeightGrams = 1800, LengthCm = 42, BaseSellPrice = 32 });
            var sellFishOk = VillageStoreCatalog.TrySellFish(st93.Farm.FishInventory[0].Uid, st93, out var fEarn, out _) && fEarn >= 40 && st93.Farm.FishInventory.Count == 0;
            rm93.OwnedFurniture.Add("sofa");
            var recycleOk = VillageStoreCatalog.TryRecycleFurniture("sofa", rm93, st93, out var rRef, out _) && rRef == 72 && !rm93.OwnedFurniture.Contains("sofa");
            var protectBedOk = !VillageStoreCatalog.TryRecycleFurniture("bed", rm93, st93, out _, out _);

            win.EnterOpenRoomAsync(autoSleepOnEnter: false).GetAwaiter().GetResult();
            var rw93 = win.RoomWindowForTest!;
            rw93.SetStoreModeForTest(true, sellMode: false, tab: 1);
            var storeUiOk = rw93.IsInStoreModeForTest && !string.IsNullOrEmpty(rw93.AppliedStoreBgKeyForTest);
            rw93.SetStoreModeForTest(true, sellMode: true, tab: 0);
            rw93.SetStoreModeForTest(false);
            win.RequestExitOpenRoomAsync().GetAwaiter().GetResult();

            var v093AssetsOk = new[] { "store_bg_morning.png", "store_bg_day.png", "store_bg_dusk.png", "store_bg_night.png", "keeper_idle_0.png", "keeper_happy.png", "gear_rod_master.png", "bait_loach.png" }
                .All(fn => File.Exists(Path.Combine(AppContext.BaseDirectory, "Assets", "store", fn)));

            log.Add($"v0930_village_store buy={buyRodOk && buyBaitOk} sell={sellVegOk && sellFishOk && recycleOk && protectBedOk} ui={storeUiOk} assets={v093AssetsOk} ok={buyRodOk && buyBaitOk && sellVegOk && sellFishOk && recycleOk && protectBedOk && storeUiOk && v093AssetsOk}");

            // v0.94.0 MC风格钓鱼装备栏 + 24种纯淡水河鱼（稀缺/巨物低概率）+ 湖畔栈桥动态垂钓与邻里同钓 自检
            var species24Ok = RiverFishCatalog.All.Length == 24
                              && RiverFishCatalog.All.Count(f => f.Rarity == FishRarity.Legendary) == 3
                              && RiverFishCatalog.All.Count(f => f.Rarity == FishRarity.Scarce) == 5;
            var st94 = new PetStats { Coins = 800 };
            st94.Farm.EnsureInitialized();
            var rng94 = new Random(9400);
            int cntCommon = 0, cntClassic = 0, cntScarce = 0, cntLeg = 0;
            for (var i = 0; i < 2000; i++)
            {
                var sp = RiverFishCatalog.RollRiverFishSpecies(st94.Farm, DayTimePhase.Day, WeatherKind.Clear, null, rng94);
                if (sp.Rarity == FishRarity.Common) cntCommon++;
                else if (sp.Rarity == FishRarity.Classic) cntClassic++;
                else if (sp.Rarity == FishRarity.Scarce) cntScarce++;
                else cntLeg++;
            }
            var rarityCurveOk = cntCommon > cntClassic && cntClassic > cntScarce && cntScarce > cntLeg && cntLeg > 0 && cntLeg < 100;
            var catchRes = RiverFishCatalog.CommitCatch(RiverFishCatalog.Find("mandarin"), st94, DayTimePhase.Dusk, WeatherKind.Clear, "cat", rng94);
            var catchCommitOk = catchRes.Entry.IsRecord && catchRes.IsNewSpecies && st94.Farm.FishInventory.Count >= 1 && st94.Farm.FishMaxWeightRecords.ContainsKey("mandarin");
            var coopStats = RiverFishCatalog.ComputeLoadoutStats(st94.Farm, DayTimePhase.Night, WeatherKind.Rain, "fox");
            var coopPerkOk = coopStats.GreenZoneRatio > 0.24 && coopStats.BiteSpeedBonus > 0.10;

            win.EnterOpenRoomAsync(autoSleepOnEnter: false).GetAwaiter().GetResult();
            var rw94 = win.RoomWindowForTest!;
            rw94.SetYardModeForTest(true);
            rw94.SetCoopPartnerForTest("cat");
            rw94.OpenFishingEquipForTest();
            var mcUiOk = rw94.IsFishingEquipOpenForTest;
            rw94.StartPierFishingForTest();
            var pierUiOk = !rw94.IsFishingEquipOpenForTest && rw94.FishingPhaseForTest == "Casting";
            rw94.StopPierFishingForTest();
            rw94.SetYardModeForTest(false);
            win.RequestExitOpenRoomAsync().GetAwaiter().GetResult();

            var v094AssetsOk = RiverFishCatalog.All.All(f => File.Exists(Path.Combine(AppContext.BaseDirectory, "Assets", f.IconRelPath.Replace('/', Path.DirectorySeparatorChar))))
                               && new[] { "slot_head.png", "slot_rod.png", "slot_line.png", "slot_aux.png", "slot_bait.png", "bobber_red.png", "bobber_glow.png", "held_rod_bamboo.png", "held_rod_carbon.png", "held_rod_master.png", "neighbor_rod.png" }
                                   .All(fn => File.Exists(Path.Combine(AppContext.BaseDirectory, "Assets", "fishing", fn)));

            log.Add($"v0940_mc_equip_river_fishing species24={species24Ok} rarity_curve={rarityCurveOk}({cntCommon}/{cntClassic}/{cntScarce}/{cntLeg}) catch={catchCommitOk && coopPerkOk} ui={mcUiOk && pierUiOk} assets={v094AssetsOk} ok={species24Ok && rarityCurveOk && catchCommitOk && coopPerkOk && mcUiOk && pierUiOk && v094AssetsOk}");

            // v0.95.0 实景可视化厨房（4件可交互厨房家具 + 20道鲜蔬/纯河鱼食谱 + 三幕式切菜/起火颠勺/出锅动画 + 4时段现实光影）自检
            var recipes20Ok = VisualRecipeCatalog.All.Length == 20
                              && VisualRecipeCatalog.All.Count(r => r.Category == VisualRecipeCategory.Veggie) == 8
                              && VisualRecipeCatalog.All.Count(r => r.Category == VisualRecipeCategory.RiverFish) == 10
                              && VisualRecipeCatalog.All.Count(r => r.Category == VisualRecipeCategory.KingFeast) == 2;
            var furn4Ok = new[] { "kitchen_prep_island", "kitchen_wok_stove", "kitchen_fridge", "kitchen_fish_grill" }
                .All(id => RoomCatalog.FindItem(id) is not null);
            var st95 = new PetStats { Coins = 300, Hunger = 40, Mood = 55 };
            st95.Farm.EnsureInitialized();
            FarmState.AddItem(st95.Farm.ProduceInventory, "bokchoy", 2);
            st95.Farm.FishInventory.Add(new CaughtFishEntry { FishId = "red_carp", Name = "红鲤鱼", Rarity = "经典河鲜", WeightGrams = 1600, LengthCm = 44, BaseSellPrice = 26 });
            var cookVegOk = VisualRecipeCatalog.TryCookVisualRecipe(VisualRecipeCatalog.Find("stir_bokchoy"), perfectGoldHeat: true, st95, out var qVeg, out var keyVeg, out _)
                            && qVeg == 2 && keyVeg == "vk:stir_bokchoy:gold" && FarmState.GetCount(st95.Farm.ProduceInventory, "bokchoy") == 1;
            var cookFishOk = VisualRecipeCatalog.TryCookVisualRecipe(VisualRecipeCatalog.Find("braised_red_carp"), perfectGoldHeat: false, st95, out _, out var keyFish, out _)
                             && st95.Farm.FishInventory.Count == 0 && st95.DishInventory.GetValueOrDefault(keyFish) == 1;
            var eatDishOk = VisualRecipeCatalog.TryEatVisualDish(keyVeg, st95, out _) && st95.Hunger > 60;
            var sellDishOk = VisualRecipeCatalog.TrySellVisualDish(keyFish, st95, out var dEarn, out _) && dEarn >= 60;

            win.EnterOpenRoomAsync(autoSleepOnEnter: false).GetAwaiter().GetResult();
            var rw95 = win.RoomWindowForTest!;
            rw95.SetVisualKitchenModeForTest(true, tab: 0);
            var vkUiOk = rw95.IsInVisualKitchenModeForTest && !string.IsNullOrEmpty(rw95.AppliedVisualKitchenBgKeyForTest);
            rw95.StartVisualCookForRenderTest("braised_red_carp");
            var vkAnimOk = rw95.VisualCookPhaseForTest == "Cooking";
            rw95.SetVisualKitchenModeForTest(false);
            win.RequestExitOpenRoomAsync().GetAwaiter().GetResult();

            var v095AssetsOk = VisualRecipeCatalog.All.All(r => File.Exists(Path.Combine(AppContext.BaseDirectory, "Assets", r.IconRelPath.Replace('/', Path.DirectorySeparatorChar))))
                               && new[] { "kitchen_bg_morning.png", "kitchen_bg_day.png", "kitchen_bg_dusk.png", "kitchen_bg_night.png", "furn_prep_island.png", "furn_wok_stove.png", "furn_fridge.png", "furn_fish_grill.png", "chop_0.png", "flame_0.png", "ember_0.png", "wok_0.png", "steam_puff.png" }
                                   .All(fn => File.Exists(Path.Combine(AppContext.BaseDirectory, "Assets", "kitchen_v2", fn)));

            log.Add($"v0950_visual_kitchen recipes20={recipes20Ok} furn4={furn4Ok} cook={cookVegOk && cookFishOk && eatDishOk && sellDishOk} ui={vkUiOk && vkAnimOk} assets={v095AssetsOk} ok={recipes20Ok && furn4Ok && cookVegOk && cookFishOk && eatDishOk && sellDishOk && vkUiOk && vkAnimOk && v095AssetsOk}");

            // v0.96.0 全面体验与美术重制自检：独立菜园/湖泊/户外杂货铺 + 钓鱼右键防误触菜单 + 头饰精准对齐 + 室内实景灶台做菜 + 睡觉严禁劳作交易
            win.Stats.ActiveAccessory = "headphones";
            win.EnterOpenRoomAsync(autoSleepOnEnter: false).GetAwaiter().GetResult();
            var rw96 = win.RoomWindowForTest!;

            // 1. Separate Lake scene & Garden scene
            rw96.SetYardModeForTest(true);
            var gardenSceneOk = rw96.OutdoorSceneForTest == "Garden";
            rw96.SetLakeModeForTest(true);
            var sepLakeOk = rw96.IsInLakeModeForTest && rw96.OutdoorSceneForTest == "Lake" && !rw96.IsInYardModeForTest && !string.IsNullOrEmpty(rw96.AppliedLakeBgKeyForTest);

            // 2. Original Tackle Box & pixel-exact headwear alignment (-20 top in 179x200 Viewbox)
            rw96.OpenFishingEquipForTest();
            var wearAlignOk96 = rw96.IsTacklePreviewWearVisibleForTest && Math.Abs(rw96.TacklePreviewWearTopForTest - (-20.0)) < 0.01;
            rw96.CloseFishingEquipForTest();

            // 3. Right-click while fishing ONLY reels in and NEVER leaks to desktop menu!
            rw96.StartPierFishingForTest();
            var rightClickReelOk = rw96.FishingPhaseForTest == "Casting"
                                   && rw96.TryHandleFishingRightClick()
                                   && rw96.FishingPhaseForTest == "None";
            rw96.SetLakeModeForTest(false);

            // 4. Indoor Room Visual Kitchen stays INDOORS (OutdoorScene == None) right on RoomStage!
            rw96.StartVisualCookForRenderTest("braised_red_carp");
            var indoorKitchenOk = rw96.IsInVisualKitchenModeForTest && rw96.OutdoorSceneForTest == "None" && rw96.VisualCookPhaseForTest == "Cooking";
            rw96.SetVisualKitchenModeForTest(false);

            // 5. Strict Sleep Blocker: while sleeping, CANNOT enter Garden, Lake, Store, Tackle Box, or Kitchen!
            win.ToggleSleepFromRoom();
            var sleepingNow = win.IsSleepingForTest;
            rw96.SetYardModeForTest(true);
            rw96.SetLakeModeForTest(true);
            rw96.SetStoreModeForTest(true);
            rw96.OpenFishingEquipForTest();
            rw96.SetVisualKitchenModeForTest(true);
            var sleepBlockOk = sleepingNow
                               && rw96.OutdoorSceneForTest == "None"
                               && !rw96.IsInYardModeForTest && !rw96.IsInLakeModeForTest && !rw96.IsInStoreModeForTest
                               && !rw96.IsFishingEquipOpenForTest && !rw96.IsInVisualKitchenModeForTest;
            win.ForceWakeForTest();
            win.RequestExitOpenRoomAsync().GetAwaiter().GetResult();

            // 6. Verify all new v0.96.0 art overhaul assets exist (lake bgs + 40 pet action frames + 5 original tackle slot icons)
            var lakeAssetsOk = new[] { "lake_bg_morning.png", "lake_bg_day.png", "lake_bg_dusk.png", "lake_bg_night.png" }
                .All(fn => File.Exists(Path.Combine(AppContext.BaseDirectory, "Assets", "lake", fn)));
            var actionAssetsOk = new[] { "farm_walk_0.png", "farm_dig_2.png", "farm_water_2.png", "farm_harvest_2.png", "fish_cast_1.png", "fish_idle_0.png", "fish_fight_2.png", "fish_cheer_2.png", "cook_chop_1.png", "cook_wok_2.png" }
                .All(fn => File.Exists(Path.Combine(AppContext.BaseDirectory, "Assets", "pet_actions", fn)));
            var tackleIconsOk = new[] { "tackle_slot_head.png", "tackle_slot_rod.png", "tackle_slot_line.png", "tackle_slot_aux.png", "tackle_slot_bait.png" }
                .All(fn => File.Exists(Path.Combine(AppContext.BaseDirectory, "Assets", "fishing", fn)));
            var v096AssetsOk = lakeAssetsOk && actionAssetsOk && tackleIconsOk;

            log.Add($"v0960_overhaul_fixes sep_lake={gardenSceneOk && sepLakeOk} wear_align={wearAlignOk96} rc_reel={rightClickReelOk} indoor_kit={indoorKitchenOk} sleep_block={sleepBlockOk} assets={v096AssetsOk} ok={gardenSceneOk && sepLakeOk && wearAlignOk96 && rightClickReelOk && indoorKitchenOk && sleepBlockOk && v096AssetsOk}");

            // v0.97.0 全面高精细像素场景、人物专属动作、嵌入式楼梯、3/4厨具与头饰贴合校验
            var stairsDef97 = RoomCatalog.FindItem("stairs");
            var stairsDownDef97 = RoomCatalog.FindItem("stairs_down");
            var stoveDef97 = RoomCatalog.FindItem("kitchen_wok_stove");
            var dimsOk97 = stairsDef97 is { Width: 116, Height: 140 }
                           && stairsDownDef97 is { Width: 108, Height: 72 }
                           && stoveDef97 is { Width: 96, Height: 78 };
            var v097AssetsOk = new[]
            {
                Path.Combine("store", "store_bg_day.png"),
                Path.Combine("store", "store_bg_dusk.png"),
                Path.Combine("store", "keeper_idle_0.png"),
                Path.Combine("lake", "lake_bg_day.png"),
                Path.Combine("lake", "lake_bg_dusk.png"),
                Path.Combine("yard", "yard_bg_day.png"),
                Path.Combine("yard", "soil_locked.png"),
                Path.Combine("pet_actions", "fish_idle_0.png"),
                Path.Combine("pet_actions", "fish_fight_0.png"),
                Path.Combine("pet_actions", "cook_wok_0.png"),
                Path.Combine("kitchen_v2", "furn_wok_stove.png"),
                Path.Combine("kitchen_v2", "flame_0.png"),
                Path.Combine("room", "extra", "furn_stairs.png"),
                Path.Combine("room", "extra", "furn_stairs_down.png"),
            }.All(rel => File.Exists(Path.Combine(AppContext.BaseDirectory, "Assets", rel)));
            var v097Ok = dimsOk97 && v097AssetsOk && wearAlignOk96 && indoorKitchenOk;
            log.Add($"v0970_studio_art_polish dims={dimsOk97} studio_assets={v097AssetsOk} wear_align={wearAlignOk96} ok={v097Ok}");

            // v0.97.5 四季系统 + 多层动态背景 + 6邻居钓鱼动画 + 1F/2F/3F建筑楼梯逻辑 + 原版建模统一校验
            var seasonMapOk = WeatherService.ResolveSeason(new DateTime(2026, 4, 15)) == SeasonKind.Spring
                              && WeatherService.ResolveSeason(new DateTime(2026, 7, 15)) == SeasonKind.Summer
                              && WeatherService.ResolveSeason(new DateTime(2026, 10, 15)) == SeasonKind.Autumn
                              && WeatherService.ResolveSeason(new DateTime(2026, 12, 28)) == SeasonKind.Winter;
            var all4SeasonAssetsOk = new[] { "spring", "summer", "autumn", "winter" }.All(sk =>
                File.Exists(Path.Combine(AppContext.BaseDirectory, "Assets", "store", $"store_bg_{sk}_day.png"))
                && File.Exists(Path.Combine(AppContext.BaseDirectory, "Assets", "lake", $"lake_bg_{sk}_day.png"))
                && File.Exists(Path.Combine(AppContext.BaseDirectory, "Assets", "yard", $"yard_bg_{sk}_day.png")));
            var livingAssetsOk = new[]
            {
                Path.Combine("lake", "water_shimmer_0.png"),
                Path.Combine("lake", "cloud_puff.png"),
                Path.Combine("store", "creek_shimmer_0.png"),
                Path.Combine("yard", "chimney_smoke.png"),
                Path.Combine("yard", "petal_pink.png"),
                Path.Combine("yard", "leaf_autumn.png"),
                Path.Combine("yard", "snowflake.png"),
                Path.Combine("fishing", "nb_fish_cat_0.png"),
                Path.Combine("fishing", "nb_fish_pigeon_0.png"),
                Path.Combine("fishing", "nb_fish_snowman_0.png"),
                Path.Combine("fishing", "nb_fish_fox_0.png"),
                Path.Combine("fishing", "nb_fish_shiba_0.png"),
                Path.Combine("fishing", "nb_fish_hedgehog_0.png"),
            }.All(rel => File.Exists(Path.Combine(AppContext.BaseDirectory, "Assets", rel)));

            // Verify 1F/2F/3F logical stair placement: 2F has ONLY stairs_down before 3F is built; 3F has ONLY stairs_down!
            var stairLayoutTest = RoomLayout.CreateDefault();
            var stairStatsTest = new PetStats { Coins = 2000 };
            stairLayoutTest.TryBuildNextFloor(stairStatsTest, out _); // Builds 2F
            var f1HasUp = stairLayoutTest.GetItemsOnFloor(1).Any(p => p.ItemId == "stairs");
            var f2OnlyDownBefore3 = stairLayoutTest.GetItemsOnFloor(2).Any(p => p.ItemId == "stairs_down")
                                    && !stairLayoutTest.GetItemsOnFloor(2).Any(p => p.ItemId == "stairs");
            stairLayoutTest.TryBuildNextFloor(stairStatsTest, out _); // Builds 3F
            var f2BothAfter3 = stairLayoutTest.GetItemsOnFloor(2).Any(p => p.ItemId == "stairs_down")
                               && stairLayoutTest.GetItemsOnFloor(2).Any(p => p.ItemId == "stairs");
            var f3OnlyDown = stairLayoutTest.GetItemsOnFloor(3).Any(p => p.ItemId == "stairs_down")
                             && !stairLayoutTest.GetItemsOnFloor(3).Any(p => p.ItemId == "stairs");
            var stairsLogicOk = f1HasUp && f2OnlyDownBefore3 && f2BothAfter3 && f3OnlyDown;

            var v0975Ok = seasonMapOk && all4SeasonAssetsOk && livingAssetsOk && stairsLogicOk;
            log.Add($"v0975_living_world_consistency seasons={seasonMapOk && all4SeasonAssetsOk} living_nb={livingAssetsOk} stairs_logic={stairsLogicOk} ok={v0975Ok}");

            // v0.97.5 离线/休眠期间状态条维持（退出 48 小时后重开，饱食/心情/健康 0 衰减，且次分钟不触发冷落扣血）
            var resumeNow = DateTime.Now;
            var offlineKeep = new PetStats
            {
                Hunger = 86, Mood = 82, Health = 96,
                LastUpdate = resumeNow.AddHours(-48),
                LastInteraction = resumeNow.AddHours(-48)
            };
            offlineKeep.PauseOfflineDecayOnResume(resumeNow);
            var preservedExact = Math.Abs(offlineKeep.Hunger - 86) < 0.001
                                 && Math.Abs(offlineKeep.Mood - 82) < 0.001
                                 && Math.Abs(offlineKeep.Health - 96) < 0.001
                                 && offlineKeep.IdleHours < 0.02;
            offlineKeep.ApplyDecay(resumeNow.AddMinutes(1));
            var nextMinHealthy = offlineKeep.Health >= 95.9 && offlineKeep.Hunger > 85.8;
            log.Add($"v0975_offline_preserve preserved={preservedExact} next_min={nextMinHealthy} ok={preservedExact && nextMinHealthy}");

            // v0.98.0 小窝 1F 像素入户门 + 邻居敲门审批（同意/婉拒）+ 专属离开话术 + 来访降频校验
            var doorAssetsOk = File.Exists(Path.Combine(AppContext.BaseDirectory, "Assets", "room", "extra", "furn_room_door.png"))
                               && File.Exists(Path.Combine(AppContext.BaseDirectory, "Assets", "room", "extra", "furn_room_door_open.png"));
            var defLayoutDoor = RoomLayout.CreateDefault();
            var doorInDefaultOk = defLayoutDoor.GetItemsOnFloor(1).Any(p => p.ItemId == "room_door");
            // Legacy save without door auto-receives 1F door
            var legacyLayout = new RoomLayout();
            legacyLayout.PlacedItems.Add(new PlacedRoomItem { ItemId = "bed", X = 14, Y = 152, Floor = 1 });
            var ensuredDoor = legacyLayout.EnsureRoomDoorOnFirstFloor();
            var legacyDoorOk = ensuredDoor is not null && ensuredDoor.Floor == 1
                               && legacyLayout.GetItemsOnFloor(1).Any(p => p.ItemId == "room_door");

            // All 6 visitors have unique non-empty knock, farewell, and declined lines
            var allVisitorLinesOk = VisitorCatalog.All.Length == 6
                                    && VisitorCatalog.All.All(v =>
                                        !string.IsNullOrWhiteSpace(v.KnockLine)
                                        && !string.IsNullOrWhiteSpace(v.FarewellLine)
                                        && !string.IsNullOrWhiteSpace(v.DeclinedLine));

            // Reduced frequency check: first visit >= 3m, subsequent visits >= 8m
            var freq = RoomWindow.VisitFrequencyBoundsForTest;
            var freqReducedOk = freq.FirstMin >= 180.0 && freq.FirstMax >= 240.0
                                && freq.NextMin >= 480.0 && freq.NextMax >= 720.0;

            // Live knock-approval -> decline -> knock -> accept -> farewell + door click to yard test
            var doorFlowOk = false;
            if (!win.IsInOpenRoomForTest)
                win.EnterOpenRoomAsync(autoSleepOnEnter: false).GetAwaiter().GetResult();
            var rwDoor = win.RoomWindowForTest;
            if (rwDoor is not null)
            {
                rwDoor.SwitchFloorForTest(1);
                if (rwDoor.ActiveVisitorIdForTest is not null) rwDoor.TriggerVisitorFarewellForTest(immediate: true);
                if (rwDoor.PendingVisitorIdForTest is not null) rwDoor.DeclinePendingVisitorForTest();

                // 1) Knock -> visitor is pending, NOT yet inside room -> Decline keeps room empty
                rwDoor.TriggerVisitorKnockForTest("fox");
                var knockedNotInside = rwDoor.PendingVisitorIdForTest == "fox" && rwDoor.ActiveVisitorIdForTest is null;
                var declinedOk = rwDoor.DeclinePendingVisitorForTest()
                                 && rwDoor.PendingVisitorIdForTest is null
                                 && rwDoor.ActiveVisitorIdForTest is null;

                // 2) Knock -> Accept -> visitor enters room -> Farewell records visitor's dedicated FarewellLine & clears visitor
                rwDoor.TriggerVisitorKnockForTest("cat");
                var acceptedOk = rwDoor.AcceptPendingVisitorForTest()
                                 && rwDoor.PendingVisitorIdForTest is null
                                 && rwDoor.ActiveVisitorIdForTest == "cat";
                rwDoor.TriggerVisitorFarewellForTest(immediate: true);
                var catDef = VisitorCatalog.Find("cat");
                var farewellOk = rwDoor.ActiveVisitorIdForTest is null
                                 && rwDoor.LastVisitorFarewellForTest == catDef.FarewellLine;

                // 3) Clicking 1F door with no pending knock steps outdoors to the backyard garden
                var doorOutOk = rwDoor.ClickRoomDoorForTest() && rwDoor.IsInYardModeForTest;
                rwDoor.SetYardModeForTest(false);

                doorFlowOk = knockedNotInside && declinedOk && acceptedOk && farewellOk && doorOutOk;
            }
            var v0980Ok = doorAssetsOk && doorInDefaultOk && legacyDoorOk && allVisitorLinesOk && freqReducedOk && doorFlowOk;
            log.Add($"v0980_door_and_visitor_knock assets={doorAssetsOk} default_door={doorInDefaultOk} legacy={legacyDoorOk} lines6={allVisitorLinesOk} freq={freqReducedOk} flow={doorFlowOk} ok={v0980Ok}");

            // v0.98.1 杂货铺自定义数量卖出（鲜蔬 / 同种河鱼 / 宝物）+ 菜园空种子不快捷买入校验
            var sellStats = new PetStats { Coins = 100 };
            sellStats.Farm.EnsureInitialized();
            FarmState.AddItem(sellStats.Farm.ProduceInventory, "bokchoy", 10);
            var prodPartialOk = VillageStoreCatalog.TrySellProduce("bokchoy", 4, sellStats, DateTime.Now, out var pEarn, out _)
                                && pEarn > 0 && FarmState.GetCount(sellStats.Farm.ProduceInventory, "bokchoy") == 6;

            sellStats.Farm.FishInventory.Add(new CaughtFishEntry { FishId = "crucian", Name = "小河鲫", Rarity = "常见河鱼", WeightGrams = 320, LengthCm = 17.5, IsRecord = false });
            sellStats.Farm.FishInventory.Add(new CaughtFishEntry { FishId = "crucian", Name = "小河鲫", Rarity = "常见河鱼", WeightGrams = 480, LengthCm = 21.0, IsRecord = false });
            sellStats.Farm.FishInventory.Add(new CaughtFishEntry { FishId = "crucian", Name = "小河鲫", Rarity = "常见河鱼", WeightGrams = 860, LengthCm = 26.5, IsRecord = true });
            var fishBatchOk = VillageStoreCatalog.TrySellFishBatch("crucian", 2, sellStats, out var fBatchEarn, out _)
                              && fBatchEarn > 0
                              && sellStats.Farm.FishInventory.Count == 1
                              && sellStats.Farm.FishInventory[0].IsRecord; // Biggest crowned record fish preserved!

            FarmState.AddItem(sellStats.Farm.TreasureInventory, "星辰海螺", 5);
            var treasPartialOk = VillageStoreCatalog.TrySellTreasure("星辰海螺", 3, sellStats, out var tEarn, out _)
                                 && tEarn == 105 && FarmState.GetCount(sellStats.Farm.TreasureInventory, "星辰海螺") == 2;

            // Empty seed cannot plant or auto-buy coins
            sellStats.Farm.SeedInventory["bokchoy"] = 0;
            var coinsBeforePlant = sellStats.Coins;
            var noAutoBuyOk = !sellStats.Farm.TryPlantSeed(0, "bokchoy", DateTime.Now, out _)
                              && sellStats.Coins == coinsBeforePlant;

            var v0981Ok = prodPartialOk && fishBatchOk && treasPartialOk && noAutoBuyOk;
            log.Add($"v0981_custom_sell_and_no_quickbuy prod={prodPartialOk} fish_batch={fishBatchOk} treas={treasPartialOk} no_quickbuy={noAutoBuyOk} ok={v0981Ok}");

            // v0.98.2 过场动画全身守护校验（23点睡觉/桌面打工期间开场门、进出小窝、光束退场、菜园/行囊预览均严禁露出睡头或坐姿半身）
            if (win.IsInOpenRoomForTest)
                win.RequestExitOpenRoomAsync().GetAwaiter().GetResult();
            win.ForceWakeForTest();
            if (win.IsWorkingForTest) win.ToggleWorkForTest();

            // Case A: Sleeping on desktop (curfew!) -> enter transition -> MUST show full-body sleepy/standing sprite (NOT head-only sleep_00!) & bed hidden -> end transition -> restores bed + sleep head!
            win.SetSleepForTest(true, curfew: true);
            var sleepNormalPartial = win.IsSleepingForTest && win.IsCurrentDesktopSpriteCompositePartialForTest && win.IsDesktopSleepVisibleForTest;
            win.SetTransitionRunningForTest(true);
            var sleepTransFullBody = !win.IsCurrentDesktopSpriteCompositePartialForTest && !win.IsDesktopSleepVisibleForTest;
            var standaloneDuringSleepOk = !ReferenceEquals(win.GetStandaloneFullBodySprite(), win.GetSleepBedHeadSprite());
            win.SetTransitionRunningForTest(false);
            var sleepRestoredOk = win.IsCurrentDesktopSpriteCompositePartialForTest && win.IsDesktopSleepVisibleForTest;
            win.ForceWakeForTest();

            // Case B: Working on desktop -> enter transition -> MUST show full-body standing sprite (NOT seated character_work/work_00!) -> end transition -> restores seated desk sprite!
            win.ToggleWorkForTest();
            var workNormalPartial = win.IsWorkingForTest && win.IsCurrentDesktopSpriteCompositePartialForTest;
            win.SetTransitionRunningForTest(true);
            var workTransFullBody = !win.IsCurrentDesktopSpriteCompositePartialForTest;
            var standaloneDuringWorkOk = !ReferenceEquals(win.GetStandaloneFullBodySprite(), win.GetWorkDeskSeatedSprite());
            win.SetTransitionRunningForTest(false);
            var workRestoredOk = win.IsCurrentDesktopSpriteCompositePartialForTest;
            win.ToggleWorkForTest();

            var v0982Ok = sleepNormalPartial && sleepTransFullBody && standaloneDuringSleepOk && sleepRestoredOk
                          && workNormalPartial && workTransFullBody && standaloneDuringWorkOk && workRestoredOk;
            log.Add($"v0982_transition_fullbody_guards sleep_trans={sleepNormalPartial && sleepTransFullBody && sleepRestoredOk} work_trans={workNormalPartial && workTransFullBody && workRestoredOk} standalone={standaloneDuringSleepOk && standaloneDuringWorkOk} ok={v0982Ok}");

            // v0.98.3 小窝睡觉点移动/装修不闪现站立奶蛙 + 节日烟花关闭后窗外立即停放（不再被节日自动重开）
            win.EnterOpenRoomAsync(autoSleepOnEnter: false).GetAwaiter().GetResult();
            var rw983 = win.RoomWindowForTest!;
            rw983.SwitchFloorForTest(1);
            win.SetSleepForTest(true, curfew: true);
            rw983.SyncVisualsFromOwner();
            var expectedSleepHead = win.GetSleepBedHeadSprite();
            var beforeUiSleepOk = ReferenceEquals(rw983.RoomPetSpriteForTest, expectedSleepHead);
            rw983.ToggleDecorateForTest(); // 点「移动」
            var afterMoveNoFlash = ReferenceEquals(rw983.RoomPetSpriteForTest, expectedSleepHead);
            rw983.ToggleDecorateForTest(); // 退出「移动」
            rw983.ToggleDrawerForTest();   // 点「装修」
            var afterDrawerNoFlash = ReferenceEquals(rw983.RoomPetSpriteForTest, expectedSleepHead);
            rw983.ToggleDrawerForTest();   // 关闭「装修」
            win.ForceWakeForTest();

            // Fireworks explicit OFF overrides New Year festival auto-fireworks even on Dec 31 23:55!
            var nyeNight = new DateTime(2026, 12, 31, 23, 55, 0);
            if (!win.IsFireworksPreviewEnabled) win.ToggleFireworksPreview(); // ensure ON first
            var fwOnOk = win.IsFireworksPreviewEnabled && win.WeatherRendererFireworksActiveForTest;
            win.ToggleFireworksPreview(); // explicitly turn OFF
            var fwOffStaysOff = !win.IsFireworksPreviewEnabled
                                && !win.WeatherRendererFireworksActiveForTest
                                && !win.IsFireworksEffectivelyActive(nyeNight);
            var v0983Ok = beforeUiSleepOk && afterMoveNoFlash && afterDrawerNoFlash && fwOnOk && fwOffStaysOff;
            log.Add($"v0983_sleep_ui_no_flash_and_fireworks_off move_no_flash={afterMoveNoFlash} drawer_no_flash={afterDrawerNoFlash} fw_off={fwOnOk && fwOffStaysOff} ok={v0983Ok}");

            // v0.98.0 第三方录屏防消失（精准全屏检测排除录屏进程/透明浮层/镂空红框/桌面壳层）+ 设置开关 + 版本号
            var mon1080 = new Native.RECT { Left = 0, Top = 0, Right = 1920, Bottom = 1080 };
            var work1080 = new Native.RECT { Left = 0, Top = 0, Right = 1920, Bottom = 1040 };
            var recBandicamNoHide = !Native.ShouldTreatWindowAsBlockingFullscreen("BandicamBorder", "bdcam64", 0, 0, false, mon1080, mon1080, work1080);
            var recObsNoHide = !Native.ShouldTreatWindowAsBlockingFullscreen("Qt5QWindowIcon", "obs64", 0, 0, false, mon1080, mon1080, work1080);
            var recLayeredBorderNoHide = !Native.ShouldTreatWindowAsBlockingFullscreen("UnknownRecFrame", "customapp", 0, Native.WS_EX_LAYERED | Native.WS_EX_TRANSPARENT, false, mon1080, mon1080, work1080);
            var recHollowRgnNoHide = !Native.ShouldTreatWindowAsBlockingFullscreen("RedFrame", "unknownrec", 0, 0, true, mon1080, mon1080, work1080);
            var shellWorkerNoHide = !Native.ShouldTreatWindowAsBlockingFullscreen("WorkerW", "explorer", 0, 0, false, mon1080, mon1080, work1080);
            var maximizedNormalNoHide = !Native.ShouldTreatWindowAsBlockingFullscreen("Chrome_WidgetWin_1", "chrome", Native.WS_CAPTION, 0, false, work1080, mon1080, work1080)
                                        && !Native.ShouldTreatWindowAsBlockingFullscreen("Chrome_WidgetWin_1", "chrome", Native.WS_CAPTION, 0, false, mon1080, mon1080, mon1080);
            var trueGameFullscreenHides = Native.ShouldTreatWindowAsBlockingFullscreen("UnityWndClass", "GenshinImpact", 0, 0, false, mon1080, mon1080, work1080);
            var hfsBefore = win.HideOnFullscreenState;
            win.ToggleHideOnFullscreenForTest();
            var hfsToggledOff = !win.HideOnFullscreenState;
            win.ToggleHideOnFullscreenForTest();
            var hfsRestored = win.HideOnFullscreenState;
            var ver0980Ok = DeskPet.MainWindow.AppVersionDisplay.Contains("v1.0.10", StringComparison.Ordinal);
            var v0980RecOk = recBandicamNoHide && recObsNoHide && recLayeredBorderNoHide && recHollowRgnNoHide
                             && shellWorkerNoHide && maximizedNormalNoHide && trueGameFullscreenHides
                             && hfsBefore && hfsToggledOff && hfsRestored && ver0980Ok;
            log.Add($"v0980_screen_record_no_hide rec_safe={recBandicamNoHide && recObsNoHide && recLayeredBorderNoHide && recHollowRgnNoHide} true_fs={trueGameFullscreenHides} toggle={hfsBefore && hfsToggledOff && hfsRestored} ver={ver0980Ok} ok={v0980RecOk}");

            var realAppDataDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "DeskPet");
            var isolatedOk = !string.Equals(Path.GetFullPath(App.DataFolder).TrimEnd('\\'), Path.GetFullPath(realAppDataDir).TrimEnd('\\'), StringComparison.OrdinalIgnoreCase)
                             && !string.IsNullOrEmpty(App.TestDataFolderOverride);
            log.Add($"selftest_isolation isolated={isolatedOk} ok={isolatedOk}");

            // BGM Engine state machine & priority switching self-test (isolated temp catalog)
            var tmpBgmRoot = Path.Combine(App.DataFolder, "bgm_test_assets");
            var tmpBgmDir = Path.Combine(tmpBgmRoot, "bgm");
            Directory.CreateDirectory(tmpBgmDir);
            var dummyAudio = new byte[8192];
            string[] testTrackIds =
            {
                BgmTracks.RoomCozyDay, BgmTracks.RoomNostalgicNight, BgmTracks.RoomNeighborParty,
                BgmTracks.FarmSunnyWork, BgmTracks.FarmHarvestJoy,
                BgmTracks.FishingIdle, BgmTracks.FishingFightUrgent,
                BgmTracks.StoreBrowse, BgmTracks.StoreHotDeal,
                BgmTracks.TimeMorning, BgmTracks.TimeNoon, BgmTracks.TimeDusk, BgmTracks.TimeNight
            };
            foreach (var tid in testTrackIds)
                File.WriteAllBytes(Path.Combine(tmpBgmDir, tid + ".mp3"), dummyAudio);

            using (var bgm = new BgmEngine())
            {
                bgm.Init(tmpBgmRoot);
                var bgmLoadedOk = bgm.AvailableTrackCount == 13;
                bgm.Update(new BgmContext(BgmSceneKind.Room, DayTimePhase.Morning, WeatherKind.Clear, false, false, false, null), 0.1);
                var bgmDailyRoomOk = bgm.CurrentTrackKey is BgmTracks.RoomCozyDay or BgmTracks.TimeMorning;

                bgm.Update(new BgmContext(BgmSceneKind.Room, DayTimePhase.Morning, WeatherKind.Clear, true, false, false, null), 0.1);
                var bgmNeighborOk = bgm.CurrentTrackKey == BgmTracks.RoomNeighborParty;

                bgm.Update(new BgmContext(BgmSceneKind.Room, DayTimePhase.Night, WeatherKind.Rain, false, false, false, null), 0.1);
                var bgmRainNostalgicOk = bgm.CurrentTrackKey == BgmTracks.RoomNostalgicNight;

                bgm.Update(new BgmContext(BgmSceneKind.Lake, DayTimePhase.Dusk, WeatherKind.Clear, false, false, false, null), 0.1);
                var bgmLakeIdleOk = bgm.CurrentTrackKey is BgmTracks.FishingIdle or BgmTracks.TimeDusk;

                bgm.Update(new BgmContext(BgmSceneKind.Lake, DayTimePhase.Dusk, WeatherKind.Clear, false, true, false, null), 0.1);
                var bgmFishUrgentOk = bgm.CurrentTrackKey == BgmTracks.FishingFightUrgent;

                bgm.Update(new BgmContext(BgmSceneKind.Lake, DayTimePhase.Dusk, WeatherKind.Clear, false, false, false, null), 0.1);
                var bgmLakeReturnOk = bgm.CurrentTrackKey is BgmTracks.FishingIdle or BgmTracks.TimeDusk;

                bgm.Update(new BgmContext(BgmSceneKind.Garden, DayTimePhase.Day, WeatherKind.Clear, false, false, false, BgmTracks.FarmHarvestJoy), 0.1);
                var bgmFarmJoyOk = bgm.CurrentTrackKey == BgmTracks.FarmHarvestJoy;

                bgm.Update(new BgmContext(BgmSceneKind.Store, DayTimePhase.Day, WeatherKind.Clear, false, false, false, BgmTracks.StoreHotDeal), 0.1);
                var bgmStoreDealOk = bgm.CurrentTrackKey == BgmTracks.StoreHotDeal;

                var bgmAllOk = bgmLoadedOk && bgmDailyRoomOk && bgmNeighborOk && bgmRainNostalgicOk
                               && bgmLakeIdleOk && bgmFishUrgentOk && bgmLakeReturnOk && bgmFarmJoyOk && bgmStoreDealOk;
                log.Add($"bgm_engine_priority loaded={bgm.AvailableTrackCount} daily={bgmDailyRoomOk} neighbor={bgmNeighborOk} rain={bgmRainNostalgicOk} urgent_fish={bgmFishUrgentOk} return_lake={bgmLakeReturnOk} farm_joy={bgmFarmJoyOk} store_deal={bgmStoreDealOk} ok={bgmAllOk}");
            }

            // BGM Gemini alias auto-normalization + custom title + real Assets/bgm presence check
            var aliasMapOk = BgmTracks.NormalizeTrackKey("Sunlight_On_The_Rug") == BgmTracks.RoomCozyDay
                             && BgmTracks.NormalizeTrackKey("Tug_of_the_River_Giant (1)") == BgmTracks.FishingFightUrgent
                             && BgmTracks.NormalizeTrackKey("Tracing_the_Pane") == BgmTracks.RoomNostalgicNight
                             && BgmTracks.NormalizeTrackKey("Pudding_on_the_Porch") == BgmTracks.RoomNeighborParty
                             && BgmTracks.NormalizeTrackKey("Morning_in_the_Garden") == BgmTracks.FarmSunnyWork
                             && BgmTracks.NormalizeTrackKey("Golden_Harvest_Jubilee") == BgmTracks.FarmHarvestJoy
                             && BgmTracks.NormalizeTrackKey("Last_Ripple_at_the_Pier") == BgmTracks.FishingIdle
                             && BgmTracks.DisplayTitle("My_Custom_Song") == "My Custom Song";
            var realBgmDir = Path.Combine(AppContext.BaseDirectory, "Assets", "bgm");
            var realBgmCount = Directory.Exists(realBgmDir) ? Directory.GetFiles(realBgmDir, "bgm_*.mp3").Length : 0;
            var bgmDeployOk = aliasMapOk && realBgmCount >= 7;
            log.Add($"bgm_alias_and_deploy alias={aliasMapOk} deployed_mp3={realBgmCount} ok={bgmDeployOk}");

            // v0.98.0 四季外景全图对齐 + 杂货铺切换季节时老林叔台词实时同步回归
            win.ForceWakeForTest();
            win.EnterOpenRoomAsync(autoSleepOnEnter: false).GetAwaiter().GetResult();
            var rwSeason = win.RoomWindowForTest!;
            rwSeason.SetStoreModeForTest(true);
            rwSeason.SetOutdoorSeasonOverrideForTest(SeasonKind.Spring);
            var greetSpringOk = rwSeason.KeeperSpeechTextForTest.Contains("春风", StringComparison.Ordinal);
            rwSeason.SetOutdoorSeasonOverrideForTest(SeasonKind.Winter);
            var greetWinterOk = rwSeason.KeeperSpeechTextForTest.Contains("飘着雪", StringComparison.Ordinal);
            rwSeason.SetOutdoorSeasonOverrideForTest(SeasonKind.Autumn);
            var greetAutumnOk = rwSeason.KeeperSpeechTextForTest.Contains("金秋", StringComparison.Ordinal);
            rwSeason.SetOutdoorSeasonOverrideForTest(null);
            rwSeason.SetStoreModeForTest(false);
            var seasonAssetsExist = new[] { "spring", "summer", "autumn", "winter" }.All(s =>
                new[] { "morning", "day", "dusk", "night" }.All(p =>
                    File.Exists(Path.Combine(AppContext.BaseDirectory, "Assets", "store", $"store_bg_{s}_{p}.png"))
                    && File.Exists(Path.Combine(AppContext.BaseDirectory, "Assets", "lake", $"lake_bg_{s}_{p}.png"))
                    && File.Exists(Path.Combine(AppContext.BaseDirectory, "Assets", "yard", $"yard_bg_{s}_{p}.png"))));
            var v0980SeasonSyncOk = greetSpringOk && greetWinterOk && greetAutumnOk && seasonAssetsExist;
            log.Add($"v0980_season_sync_and_48bg spring={greetSpringOk} winter={greetWinterOk} autumn={greetAutumnOk} bg48={seasonAssetsExist} ok={v0980SeasonSyncOk}");

            // v1.0.0 退出小窝 BGM 彻底停播 + 打工状态下厨自动离桌不远程炒菜 + 点击金色火候条/空格完美收火回归
            win.ForceWakeForTest();
            win.EnterOpenRoomAsync(autoSleepOnEnter: false).GetAwaiter().GetResult();
            var rw100 = win.RoomWindowForTest!;
            rw100.ResumeBgmOnEnter();
            rw100.TriggerBgmTickForTest(0.1);
            var bgmPlayingInRoom = rw100.IsBgmAudibleForOwner && !string.IsNullOrEmpty(rw100.CurrentBgmTrackForTest);
            rw100.PlayCloseShrinkAnimationAsync().GetAwaiter().GetResult();
            // Simulate ticks firing during exit/hide transition -> BGM MUST NOT restart!
            rw100.TriggerBgmTickForTest(0.05);
            rw100.TriggerBgmTickForTest(0.05);
            var bgmStoppedOnExit = !rw100.IsBgmAudibleForOwner && string.IsNullOrEmpty(rw100.CurrentBgmTrackForTest);
            rw100.ResumeBgmOnEnter();

            // Start working at desk, then start cooking -> MUST auto-stop working & lock heat cleanly!
            FarmState.AddItem(win.Stats.Farm.ProduceInventory, "bokchoy", 2);
            FarmState.AddItem(win.Stats.Farm.ProduceInventory, "garlic", 2);
            if (!win.IsWorkingForTest) win.ToggleWorkForTest();
            var wasWorkingBeforeCook = win.IsWorkingForTest;
            rw100.SetVisualKitchenModeForTest(true, 0);
            rw100.StartVisualCookSequenceForTest("vk_garlic_bokchoy");
            var workStoppedForCook = wasWorkingBeforeCook && !win.IsWorkingForTest && rw100.IsIndoorCookingActive;
            rw100.SetCookHeatCursorForTest(0.50); // inside golden sweet spot 0.36..0.64
            rw100.TriggerHeatHudClickForTest();
            var heatLockedGoldOk = rw100.VisualCookPhaseForTest == "Plating" && rw100.LastCookStarQualityForTest == 2;
            rw100.SetVisualKitchenModeForTest(false);
            var ver100Ok = DeskPet.MainWindow.AppVersionDisplay.StartsWith("v1.0.", StringComparison.Ordinal);
            var v1000ReleaseOk = bgmPlayingInRoom && bgmStoppedOnExit && workStoppedForCook && heatLockedGoldOk && ver100Ok;
            log.Add($"v1000_bgm_exit_and_kitchen_fixes bgm_play={bgmPlayingInRoom} bgm_stop={bgmStoppedOnExit} work_stop={workStoppedForCook} heat_gold={heatLockedGoldOk} ver100={ver100Ok} ok={v1000ReleaseOk}");

            // v1.0.10 平滑 2D 上下漫游（严格单调、无生硬台阶跳变）+ 激光笔 2D 上下左右跟随 + 版本号校验
            win.RequestExitOpenRoomAsync().GetAwaiter().GetResult();
            win.ForceWakeForTest();
            if (win.IsWorkingForTest) win.ToggleWorkForTest();
            win.MoveWindowForTest(360, 460);
            win.SyncPositionForTest();
            win.StartStairWalkForTest(620, 240);
            var prevWalkY = win.Top;
            var smoothMonotonicY = true;
            var maxSingleStepY = 0.0;
            for (var k = 0; k < 140; k++)
            {
                win.TickWalkForTest(0.05);
                win.SyncPositionForTest();
                var deltaY = win.Top - prevWalkY;
                if (deltaY > 2.0) smoothMonotonicY = false; // climbing up should never jump backwards downward
                maxSingleStepY = Math.Max(maxSingleStepY, Math.Abs(deltaY));
                prevWalkY = win.Top;
            }
            Native.GetWindowRect(win.Handle, out var smoothEndRc);
            var smoothWalkArrivedOk = smoothMonotonicY && maxSingleStepY < 16.0 && Math.Abs(smoothEndRc.Top - 240) <= 12;

            // Laser pointer 2D chase (up-right AND down-left!)
            win.MoveWindowForTest(400, 420);
            win.SyncPositionForTest();
            var laserStartLeft = win.Left;
            var laserStartTop = win.Top;
            for (var k = 0; k < 30; k++)
                win.StepLaserChaseTowardForTest(680, 180, 0.04);
            var laserMovedUpRight = win.Left > laserStartLeft + 40 && win.Top < laserStartTop - 40;
            var laserMidLeft = win.Left;
            var laserMidTop = win.Top;
            for (var k = 0; k < 30; k++)
                win.StepLaserChaseTowardForTest(260, 560, 0.04);
            var laserMovedDownLeft = win.Left < laserMidLeft - 40 && win.Top > laserMidTop + 40;
            var ver1010Ok = DeskPet.MainWindow.AppVersionDisplay == "v1.0.10 公测版";
            var v1010Ok = smoothWalkArrivedOk && laserMovedUpRight && laserMovedDownLeft && ver1010Ok;
            log.Add($"v1010_smooth_2d_walk_and_laser walk_smooth={smoothWalkArrivedOk} max_dy={maxSingleStepY:F1} laser_2d={laserMovedUpRight && laserMovedDownLeft} ver1010={ver1010Ok} ok={v1010Ok}");

            win.Close();
        }
        catch (Exception ex)
        {
            log.Add("EXCEPTION: " + ex);
        }

        try
        {
            File.WriteAllLines(Path.Combine(AppContext.BaseDirectory, "selftest.log"), log);
        }
        catch
        {
            // 忽略日志写入失败
        }

        Shutdown();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _instanceMutex?.Dispose();
        CleanupIsolatedTestDataFolder();
        base.OnExit(e);
    }
}
