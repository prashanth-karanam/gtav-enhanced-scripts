using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using System.Threading;
using System.Runtime.InteropServices;
using GTA;
using GTA.Math;
using GTA.Native;

namespace NPCInteractionMod
{
    public sealed class MainScript : Script
    {
        // Lightweight built-in menu used instead of LemonUI. This keeps the mod
        // self-contained and makes the source-script install path reliable.
        private sealed class NativeItem
        {
            public NativeItem(string title, string description)
            {
                Title = title ?? string.Empty;
                Description = description ?? string.Empty;
            }

            public string Title { get; private set; }
            public string Description { get; private set; }
            public event EventHandler Activated;

            public void Activate()
            {
                EventHandler handler = Activated;
                if (handler != null)
                {
                    handler(this, EventArgs.Empty);
                }
            }
        }

        private sealed class NativeMenu
        {
            private readonly List<NativeItem> _items = new List<NativeItem>();
            private readonly Dictionary<NativeItem, NativeMenu> _submenus =
                new Dictionary<NativeItem, NativeMenu>();
            private int _selectedIndex;

            public NativeMenu(string title, string subtitle, string description)
            {
                Title = title ?? string.Empty;
                Subtitle = subtitle ?? string.Empty;
                Description = description ?? string.Empty;
            }

            public string Title { get; private set; }
            public string Subtitle { get; private set; }
            public string Description { get; private set; }
            public NativeMenu Parent { get; private set; }
            public bool Visible { get; set; }
            public int Count { get { return _items.Count; } }

            public void Add(NativeItem item)
            {
                if (item != null)
                {
                    _items.Add(item);
                }
            }

            public void AddSubMenu(NativeMenu submenu)
            {
                if (submenu == null)
                {
                    return;
                }

                submenu.Parent = this;
                NativeItem item = new NativeItem(submenu.Subtitle, submenu.Description);
                _submenus[item] = submenu;
                _items.Add(item);
            }

            public void MoveSelection(int delta)
            {
                if (_items.Count == 0)
                {
                    _selectedIndex = 0;
                    return;
                }

                _selectedIndex += delta;
                if (_selectedIndex < 0)
                {
                    _selectedIndex = _items.Count - 1;
                }
                else if (_selectedIndex >= _items.Count)
                {
                    _selectedIndex = 0;
                }
            }

            public void ActivateSelected()
            {
                if (_items.Count == 0)
                {
                    return;
                }

                NativeItem item = _items[_selectedIndex];
                NativeMenu submenu;
                if (_submenus.TryGetValue(item, out submenu))
                {
                    Visible = false;
                    submenu.Visible = true;
                    return;
                }

                item.Activate();
            }

            public void GoBack()
            {
                if (Parent != null)
                {
                    Visible = false;
                    Parent.Visible = true;
                }
                else
                {
                    Visible = false;
                }
            }

            public void Draw()
            {
                const float left = 0.035f;
                const float width = 0.31f;
                const float headerY = 0.115f;
                const float rowHeight = 0.034f;
                const int maxRows = 12;

                DrawRect(left + (width * 0.5f), headerY, width, 0.055f, 12, 12, 12, 225);
                DrawText(Title, left + 0.009f, headerY - 0.019f, 0.43f, 255, 255, 255, 255);
                DrawText(Subtitle, left + 0.009f, headerY + 0.008f, 0.29f, 205, 205, 205, 255);

                if (_items.Count == 0)
                {
                    DrawText("No items", left + 0.009f, headerY + 0.050f, 0.31f, 220, 220, 220, 255);
                    return;
                }

                int start = 0;
                if (_selectedIndex >= maxRows)
                {
                    start = _selectedIndex - maxRows + 1;
                }

                int end = Math.Min(_items.Count, start + maxRows);
                float y = headerY + 0.053f;
                for (int i = start; i < end; i++)
                {
                    bool selected = i == _selectedIndex;
                    DrawRect(
                        left + (width * 0.5f),
                        y,
                        width,
                        rowHeight - 0.002f,
                        selected ? 235 : 22,
                        selected ? 235 : 22,
                        selected ? 235 : 22,
                        selected ? 225 : 205);

                    NativeItem item = _items[i];
                    bool submenu = _submenus.ContainsKey(item);
                    string label = submenu ? item.Title + "  >" : item.Title;
                    DrawText(
                        label,
                        left + 0.010f,
                        y - 0.013f,
                        0.31f,
                        selected ? 15 : 240,
                        selected ? 15 : 240,
                        selected ? 15 : 240,
                        255);
                    y += rowHeight;
                }

                NativeItem selectedItem = _items[_selectedIndex];
                string help = selectedItem.Description;
                if (!string.IsNullOrWhiteSpace(help))
                {
                    DrawRect(left + (width * 0.5f), y + 0.008f, width, 0.048f, 10, 10, 10, 205);
                    DrawText(help, left + 0.010f, y - 0.005f, 0.265f, 220, 220, 220, 255);
                }

                DrawText("Num8/Num2: select   Num5: choose   Num0: back", left + 0.004f, y + 0.042f, 0.245f, 235, 235, 235, 235);
            }
        }

        private sealed class ObjectPool
        {
            private readonly List<NativeMenu> _menus = new List<NativeMenu>();
            private bool _upWasDown;
            private bool _downWasDown;
            private bool _enterWasDown;
            private bool _backWasDown;

            public void Add(NativeMenu menu)
            {
                if (menu != null && !_menus.Contains(menu))
                {
                    _menus.Add(menu);
                }
            }

            public void HideAll()
            {
                foreach (NativeMenu menu in _menus)
                {
                    menu.Visible = false;
                }
            }

            public void Process()
            {
                NativeMenu visible = _menus.FirstOrDefault(x => x.Visible);
                if (visible == null)
                {
                    ResetInputEdges();
                    return;
                }

                visible.Draw();

                // Trainer-style keypad navigation. Physical key polling still works while
                // GTA controls are disabled, so menu input never leaks into the phone/frontend.
                MainScript.SuppressGameControlsWhileMenuOpen();

                bool up = IsPhysicalKeyDown(Keys.NumPad8);
                bool down = IsPhysicalKeyDown(Keys.NumPad2);
                bool enter = IsPhysicalKeyDown(Keys.NumPad5);
                bool back = IsPhysicalKeyDown(Keys.NumPad0);

                if (up && !_upWasDown)
                {
                    visible.MoveSelection(-1);
                }
                if (down && !_downWasDown)
                {
                    visible.MoveSelection(1);
                }
                if (enter && !_enterWasDown)
                {
                    visible.ActivateSelected();
                }
                if (back && !_backWasDown)
                {
                    visible.GoBack();
                }

                _upWasDown = up;
                _downWasDown = down;
                _enterWasDown = enter;
                _backWasDown = back;
            }

            private void ResetInputEdges()
            {
                _upWasDown = IsPhysicalKeyDown(Keys.NumPad8);
                _downWasDown = IsPhysicalKeyDown(Keys.NumPad2);
                _enterWasDown = IsPhysicalKeyDown(Keys.NumPad5);
                _backWasDown = IsPhysicalKeyDown(Keys.NumPad0);
            }
        }

        private static void DrawRect(float x, float y, float width, float height, int r, int g, int b, int a)
        {
            Function.Call(Hash.DRAW_RECT, x, y, width, height, r, g, b, a, false);
        }

        private static void DrawText(string text, float x, float y, float scale, int r, int g, int b, int a)
        {
            Function.Call(Hash.SET_TEXT_FONT, 0);
            Function.Call(Hash.SET_TEXT_SCALE, 0.0f, scale);
            Function.Call(Hash.SET_TEXT_COLOUR, r, g, b, a);
            Function.Call(Hash.SET_TEXT_OUTLINE);
            Function.Call(Hash.BEGIN_TEXT_COMMAND_DISPLAY_TEXT, "STRING");
            Function.Call(Hash.ADD_TEXT_COMPONENT_SUBSTRING_PLAYER_NAME, text ?? string.Empty);
            Function.Call(Hash.END_TEXT_COMMAND_DISPLAY_TEXT, x, y, 0);
        }

        private static readonly int[] MenuBlockedControls =
        {
            27,                         // INPUT_PHONE
            172, 173, 174, 175, 176, 177, // cellphone navigation/select/cancel
            188, 189, 190, 191,           // frontend up/down/left/right
            201, 202                      // frontend accept/cancel
        };

        private static void SuppressGameControlsWhileMenuOpen()
        {
            // GTA maps Arrow/Enter/Backspace to phone/frontend controls. Disable those
            // only while this menu is visible. Numpad input is read with GetAsyncKeyState.
            // The control list is static to avoid allocating an array every game tick.
            foreach (int control in MenuBlockedControls)
            {
                Function.Call(Hash.DISABLE_CONTROL_ACTION, 0, control, true);
            }
        }
        private enum ActiveAction
        {
            None,
            Carry,
            LieDown,
            SitGround,
            Kneel,
            Hug,
            Piggyback,
            FightNearby,
            WalkWaypoint,
            GuardFollow,
            HoldUp,
            Distraction,
            AssignedBodyguard,
            PhoneIdle,
            Smoke,
            Drink,
            Clipboard,
            EnjoyView,
            Dance,
            Eat,
            Exercise,
            RestTogether,
            Handshake,
            SideBySideWalk,
            ArmInArmWalk,
            DanceTogether,
            ViewTogether,
            FollowPlayer,
            StayHere,
            ComeHere,
            LookAtPlayer,
            EnterVehicle,
            Wave,
            Cheer,
            Cower,
            Flex,
            TakePhoto,
            Impatient,
            PunishmentSlaps,
            PunishmentEarSquats,
            PunishmentPushUps,
            PunishmentSitUps,
            PunishmentRunInPlace,
            PunishmentHandsUp,
            PunishmentDance
        }

        private const int MaintainIntervalMs = 500;
        private const int MovementRefreshIntervalMs = 2200;
        private const float WaypointArrivalRadius = 2.5f;
        private const float FollowRefreshDistance = 3.0f;
        private const float VehicleSearchRadius = 25.0f;
        private const float SecondaryPedRadius = 45.0f;
        private const int HotkeyDebounceMs = 180;

        [DllImport("user32.dll")]
        private static extern short GetAsyncKeyState(int virtualKey);

        private readonly ObjectPool _menuPool = new ObjectPool();
        private readonly Random _random = new Random();
        private readonly List<Prop> _spawnedProps = new List<Prop>();
        private readonly Mutex _instanceMutex;
        private readonly bool _ownsInstanceMutex;

        private readonly NativeMenu _mainMenu =
            new NativeMenu("NPC Interaction v8", "Reliable Ped Commands", "N menu | X stop action");

        private readonly NativeMenu _actionsMenu =
            new NativeMenu("NPC Interaction", "Actions", "Direct interactions with the selected NPC");

        private readonly NativeMenu _commandsMenu =
            new NativeMenu("NPC Interaction", "Commands", "Give the selected NPC a task");

        private readonly NativeMenu _idlesMenu =
            new NativeMenu("NPC Interaction", "Idles", "Persistent idle activities");

        private readonly NativeMenu _togetherMenu =
            new NativeMenu("NPC Interaction", "Together", "Player and NPC activities");

        private readonly NativeMenu _reactionsMenu =
            new NativeMenu("NPC Interaction", "Reactions", "Reliable fun reactions and ambient tasks");

        private readonly NativeMenu _punishmentsMenu =
            new NativeMenu("NPC Interaction", "Punishments", "Funny built-in GTA punishments; no extra animation pack");

        private Keys _interactionKey = Keys.N;
        private Keys _stopKey = Keys.X;
        private float _interactionRadius = 6.0f;
        private float _maximumDistance = 35.0f;
        private int _targetScanIntervalMs = 200;
        private bool _showHints = true;
        private bool _allowPolice = true;
        private bool _allowPedsInCombat = true;
        private bool _allowScriptedPeds = true;
        private bool _muteCompanionCombatVoice = true;
        private bool _enableCarry = true;
        private bool _enablePiggyback = true;
        private bool _enableArmInArm = true;

        private float _carryOffsetX = 0.27f;
        private float _carryOffsetY = 0.15f;
        private float _carryOffsetZ = 0.63f;
        private float _piggybackOffsetY = -0.07f;
        private float _piggybackOffsetZ = 0.45f;

        private Ped _selectedPed;
        private Ped _nearbyTarget;
        private Ped _secondaryPed;
        private Vehicle _commandVehicle;

        private bool _interactionActive;
        private bool _playerTaskControlled;
        private bool _selectedWasAttached;
        private bool _selectedCollisionDisabled;
        private bool _selectedPositionFrozen;
        private bool _playerPositionFrozen;

        private ActiveAction _activeAction;
        private string _activeActionName = "None";
        private int _nextTargetScanAt;
        private int _nextMaintainAt;
        private int _actionEndAt;
        private int _nextDistractionSpeechAt;
        private int _nextEatReplayAt;
        private int _nextMovementRefreshAt;
        private int _vehicleStageDeadline;
        private int _commandVehicleSeat = -2;
        private int _guardTargetHandle;
        private int _actionStartedAt;
        private int _nextHotkeyAcceptAt;
        private int _nextPunishmentStepAt;
        private int _punishmentStep;
        private bool _punishmentDownPhase;
        private int _punishmentStartupCheckAt;
        private bool _punishmentFallbackAttempted;
        private bool _interactionKeyWasDown;
        private bool _stopKeyWasDown;
        private int _selectedOriginalRelationshipGroup;
        private int _secondaryOriginalRelationshipGroup;
        private Vector3 _waypointPosition;
        private Vector3 _lastMovementPosition;

        public MainScript()
        {
            bool createdNew;
            _instanceMutex = new Mutex(
                true,
                @"Local\NPCInteractionMod.StableV7",
                out createdNew);

            _ownsInstanceMutex = createdNew;
            if (!createdNew)
            {
                GTA.UI.Screen.ShowSubtitle(
                    "NPC Interaction v8 blocked a duplicate copy. Remove old NPCInteractionMod DLL or source files.",
                    5000);
                return;
            }

            LoadSettings();
            BuildMenus();

            Tick += OnTick;
            KeyDown += OnKeyDown;
            Aborted += OnAborted;

            Interval = 0;
            GTA.UI.Screen.ShowSubtitle("NPC Interaction v8 loaded.", 1800);
        }
        private void LoadSettings()
        {
            try
            {
                ScriptSettings settings = ScriptSettings.Load(@"scripts\NPCInteractionMod.ini");
                _interactionKey = settings.GetValue("Controls", "InteractionKey", Keys.N);
                _stopKey = settings.GetValue("Controls", "StopActionKey", Keys.X);

                _interactionRadius = Math.Max(1.0f, Math.Min(15.0f,
                    settings.GetValue("General", "InteractionRadius", 6.0f)));
                _maximumDistance = Math.Max(10.0f, Math.Min(250.0f,
                    settings.GetValue("General", "MaximumDistance", 35.0f)));
                _targetScanIntervalMs = Math.Max(100, Math.Min(2000,
                    settings.GetValue("General", "TargetScanIntervalMs", 200)));
                _showHints = settings.GetValue("General", "ShowHints", true);
                _allowPolice = settings.GetValue("General", "AllowPolice", true);
                _allowPedsInCombat = settings.GetValue("General", "AllowPedsInCombat", true);
                _allowScriptedPeds = settings.GetValue("General", "AllowScriptedPeds", true);
                _muteCompanionCombatVoice = settings.GetValue("Companion", "MuteCombatVoice", true);

                _enableCarry = settings.GetValue("Experimental", "EnableCarry", true);
                _enablePiggyback = settings.GetValue("Experimental", "EnablePiggyback", true);
                _enableArmInArm = settings.GetValue("Experimental", "EnableArmInArm", true);

                _carryOffsetX = settings.GetValue("Alignment", "CarryOffsetX", 0.27f);
                _carryOffsetY = settings.GetValue("Alignment", "CarryOffsetY", 0.15f);
                _carryOffsetZ = settings.GetValue("Alignment", "CarryOffsetZ", 0.63f);
                _piggybackOffsetY = settings.GetValue("Alignment", "PiggybackOffsetY", -0.07f);
                _piggybackOffsetZ = settings.GetValue("Alignment", "PiggybackOffsetZ", 0.45f);

            }
            catch (Exception ex)
            {
                GTA.UI.Screen.ShowSubtitle("NPC Interaction: INI load failed; defaults used.", 3000);
                Log("Settings error: " + ex);
            }
        }

        private void BuildMenus()
        {
            _mainMenu.AddSubMenu(_actionsMenu);
            _mainMenu.AddSubMenu(_commandsMenu);
            _mainMenu.AddSubMenu(_idlesMenu);
            _mainMenu.AddSubMenu(_togetherMenu);
            _mainMenu.AddSubMenu(_reactionsMenu);
            _mainMenu.AddSubMenu(_punishmentsMenu);

            _menuPool.Add(_mainMenu);
            _menuPool.Add(_actionsMenu);
            _menuPool.Add(_commandsMenu);
            _menuPool.Add(_idlesMenu);
            _menuPool.Add(_togetherMenu);
            _menuPool.Add(_reactionsMenu);
            _menuPool.Add(_punishmentsMenu);

            AddAction(_actionsMenu, "Carry NPC", "Experimental carry. Walk or sprint; press X to release.", CarryNpc);
            AddAction(_actionsMenu, "Lie Down", "NPC remains lying down until X.", LieDown);
            AddAction(_actionsMenu, "Sit on Ground", "NPC remains seated until X.", SitOnGround);
            AddAction(_actionsMenu, "Friendly Greeting", "A neutral synchronized greeting.", FriendlyGreeting);
            AddAction(_actionsMenu, "Apologize / Kneel", "NPC kneels until X.", Kneel);
            AddAction(_actionsMenu, "Friendly Hug", "Short one-time hug with improved alignment.", FriendlyHug);
            AddAction(_actionsMenu, "Piggyback", "Experimental back carry; press X to release.", Piggyback);

            AddAction(_commandsMenu, "Follow Player", "NPC follows you without attacking anyone until X.", FollowPlayer);
            AddAction(_commandsMenu, "Guard Player", "NPC follows you and attacks NPCs fighting you until X.", GuardAndFollow);
            AddAction(_commandsMenu, "Stay Here", "NPC remains at the current position until X.", StayHere);
            AddAction(_commandsMenu, "Come Here", "NPC walks to you and stops nearby.", ComeHere);
            AddAction(_commandsMenu, "Walk to Map Marker", "NPC walks to your active map waypoint.", WalkToMapMarker);
            AddAction(_commandsMenu, "Fight Nearby NPC", "Starts a non-graphic unarmed fight with the nearest human NPC.", FightNearbyNpc);
            AddAction(_commandsMenu, "Hold Up / Freeze", "NPC raises hands and remains still until X.", HoldUpFreeze);
            AddAction(_commandsMenu, "Look at Player", "NPC turns and keeps looking at you until X.", LookAtPlayer);
            AddAction(_commandsMenu, "Enter Nearest Vehicle", "NPC enters a free passenger seat in the nearest usable vehicle.", EnterNearestVehicle);
            AddAction(_commandsMenu, "Exit Vehicle", "NPC leaves its current vehicle.", ExitVehicle);
            AddAction(_commandsMenu, "Flee from Player", "NPC runs away and the interaction ends.", FleeFromPlayer);
            AddAction(_commandsMenu, "Wander Around", "NPC returns to ambient wandering and the interaction ends.", WanderAround);
            AddAction(_commandsMenu, "Cause Distraction", "NPC dances and shouts while nearby NPCs react until X.", CauseDistraction);
            AddAction(_commandsMenu, "Assign Nearby Bodyguard", "A second nearby NPC follows and protects the selected NPC.", AssignNearbyBodyguard);
            AddAction(_commandsMenu, "Randomize Outfit", "Uses a compatible random outfit for this NPC model.", RandomizeOutfit);

            AddAction(_idlesMenu, "Use Phone / Relax", "Ambient phone idle until X.", PhoneRelaxIdle);
            AddAction(_idlesMenu, "Smoke Cigarette", "NPC smokes using a built-in ambient scenario until X.", SmokeCigarette);
            AddAction(_idlesMenu, "Have a Drink", "NPC uses a built-in drinking scenario until X.", HaveDrink);
            AddAction(_idlesMenu, "Clipboard / Notes", "NPC stands and checks a clipboard until X.", UseClipboard);
            AddAction(_idlesMenu, "Enjoy View", "NPC observes the surroundings until X.", EnjoyView);
            AddAction(_idlesMenu, "Dance", "Stable dance animation until X.", Dance);
            AddAction(_idlesMenu, "Eat Food", "Creates a food prop and repeats natural eating cycles until X.", EatFood);
            AddAction(_idlesMenu, "Exercise", "Looping exercise scenario until X.", Exercise);

            AddAction(_togetherMenu, "Rest Side-by-Side", "Both rest beside each other until X.", RestSideBySide);
            AddAction(_togetherMenu, "Handshake", "One-time synchronized handshake.", Handshake);
            AddAction(_togetherMenu, "Side-by-Side Walk", "NPC follows beside the player until X.", SideBySideWalk);
            AddAction(_togetherMenu, "Arm-in-Arm Walk", "Stable close side-walk behavior without entity attachment.", ArmInArmWalk);
            AddAction(_togetherMenu, "Dance Together", "Both use stable dance animations until X.", DanceTogether);
            AddAction(_togetherMenu, "Enjoy View Together", "Both observe the same direction until X.", EnjoyViewTogether);

            AddAction(_reactionsMenu, "Wave", "NPC waves once, then returns to the menu.", Wave);
            AddAction(_reactionsMenu, "Cheer / Clap", "NPC cheers and claps until X.", Cheer);
            AddAction(_reactionsMenu, "Cower", "NPC stays frightened in place until X.", Cower);
            AddAction(_reactionsMenu, "Stretch / Flex", "NPC performs a flexing idle until X.", Flex);
            AddAction(_reactionsMenu, "Take Photos", "NPC uses a paparazzi camera idle until X.", TakePhoto);
            AddAction(_reactionsMenu, "Act Impatient", "NPC performs an impatient idle until X.", ActImpatient);

            AddAction(_punishmentsMenu, "Alternating Slaps x5", "Five slower synchronized slap/backslap reps with position locking for reliability.", PunishmentSlaps);
            AddAction(_punishmentsMenu, "Squat Reps x5", "Five crouch/stand punishment reps. GTA has no exact ear-hold squat clip without an add-on animation pack.", PunishmentEarSquats);
            AddAction(_punishmentsMenu, "Push-Ups (10 sec)", "Direct built-in push-up animation with scenario fallback.", PunishmentPushUps);
            AddAction(_punishmentsMenu, "Sit-Ups (10 sec)", "Direct built-in sit-up animation with scenario fallback.", PunishmentSitUps);
            AddAction(_punishmentsMenu, "Run in Place (10 sec)", "NPC jogs in place as a funny punishment, then stops automatically.", PunishmentRunInPlace);
            AddAction(_punishmentsMenu, "Hands-Up Timeout (10 sec)", "NPC stands with hands up for ten seconds.", PunishmentHandsUp);
            AddAction(_punishmentsMenu, "Embarrassing Dance (10 sec)", "NPC performs a nightclub dance for ten seconds.", PunishmentDance);

            AddAction(_mainMenu, "Stop Current Action", "Same as pressing X.", StopCurrentActionFromMenu);
            AddAction(_mainMenu, "Release NPC", "End interaction and safely return the NPC to normal.", ReleaseNpcFromMenu);
        }
        private void AddAction(NativeMenu menu, string title, string description, Action action)
        {
            NativeItem item = new NativeItem(title, description);
            item.Activated += (sender, args) =>
            {
                try
                {
                    action();
                }
                catch (Exception ex)
                {
                    Log("Action '" + title + "' failed: " + ex);

                    try
                    {
                        if (_interactionActive)
                        {
                            StopCurrentAction(true, false);
                        }
                    }
                    catch (Exception cleanupException)
                    {
                        Log("Action recovery failed: " + cleanupException);
                    }

                    GTA.UI.Screen.ShowSubtitle(
                        "Action failed safely. Check NPCInteractionMod.log.",
                        2800);
                }
            };

            menu.Add(item);
        }

        private void OnTick(object sender, EventArgs e)
        {
            _menuPool.Process();
            PollHotkeys();

            Ped player = Game.Player.Character;
            if (!IsPedUsable(player) || player.IsDead)
            {
                if (_interactionActive)
                {
                    EndInteraction(false);
                }

                return;
            }

            if (!_interactionActive)
            {
                ScanForTarget();
                DrawIdleHint();
                return;
            }

            if (!IsPedUsable(_selectedPed) || _selectedPed.IsDead)
            {
                EndInteraction(false);
                return;
            }

            if (player.IsInVehicle() && RequiresPlayerOnFoot(_activeAction))
            {
                StopCurrentAction(true, false);
                GTA.UI.Screen.ShowSubtitle("Action stopped because the player entered a vehicle.", 2200);
            }

            if (!AllowsRemoteTarget(_activeAction))
            {
                float maxDistanceSquared = _maximumDistance * _maximumDistance;
                if (_selectedPed.Position.DistanceToSquared(player.Position) > maxDistanceSquared)
                {
                    EndInteraction(false);
                    GTA.UI.Screen.ShowSubtitle("NPC interaction ended: target is too far away.", 2500);
                    return;
                }
            }

            if (ActionUsesSecondaryPed(_activeAction) &&
                (!IsPedUsable(_secondaryPed) || _secondaryPed.IsDead))
            {
                StopCurrentAction(true, false);
                GTA.UI.Screen.ShowSubtitle("The secondary NPC is no longer available.", 2200);
            }

            DrawActiveHint();
            HandleTimedActionCompletion();
            MaintainActiveAction(player);
        }

        private void OnKeyDown(object sender, KeyEventArgs e)
        {
            TryHandleHotkey(e.KeyCode);
        }

        private void PollHotkeys()
        {
            // SHVDN KeyDown can be missed on some game/runtime combinations.
            // Poll only the two configured hotkeys as a tiny dependency-free fallback.
            bool interactionDown = IsPhysicalKeyDown(_interactionKey);
            bool stopDown = IsPhysicalKeyDown(_stopKey);

            if (interactionDown && !_interactionKeyWasDown)
            {
                TryHandleHotkey(_interactionKey);
            }

            if (stopDown && !_stopKeyWasDown)
            {
                TryHandleHotkey(_stopKey);
            }

            _interactionKeyWasDown = interactionDown;
            _stopKeyWasDown = stopDown;
        }

        private static bool IsPhysicalKeyDown(Keys key)
        {
            try
            {
                return (GetAsyncKeyState((int)key) & 0x8000) != 0;
            }
            catch
            {
                return false;
            }
        }

        private void TryHandleHotkey(Keys key)
        {
            if (Game.GameTime < _nextHotkeyAcceptAt)
            {
                return;
            }

            if (key == _stopKey)
            {
                _nextHotkeyAcceptAt = Game.GameTime + HotkeyDebounceMs;
                if (_interactionActive)
                {
                    StopCurrentAction(true, true);
                }

                return;
            }

            if (key != _interactionKey)
            {
                return;
            }

            _nextHotkeyAcceptAt = Game.GameTime + HotkeyDebounceMs;

            if (!_interactionActive)
            {
                StartInteraction();
                return;
            }

            if (IsAnyMenuVisible())
            {
                _menuPool.HideAll();
            }
            else
            {
                _mainMenu.Visible = true;
            }
        }

        private void OnAborted(object sender, EventArgs e)
        {
            EndInteraction(false);

            if (_ownsInstanceMutex)
            {
                try
                {
                    _instanceMutex.ReleaseMutex();
                }
                catch
                {
                    // The runtime may already be unloading.
                }
            }

            _instanceMutex.Dispose();
        }

        private void ScanForTarget()
        {
            if (Game.GameTime < _nextTargetScanAt)
            {
                return;
            }

            _nextTargetScanAt = Game.GameTime + Math.Max(100, _targetScanIntervalMs);
            _nearbyTarget = FindNearestSelectablePed(Game.Player.Character.Position, _interactionRadius, null);
        }

        private static void DrawLeftMiddleHintBox(string text, int highlightR, int highlightG, int highlightB)
        {
            const float boxX = 0.125f;
            const float boxY = 0.365f;
            const float boxW = 0.236f;
            const float boxH = 0.036f;

            DrawRect(boxX, boxY, boxW, boxH, 10, 12, 18, 215);
            DrawRect(boxX - (boxW * 0.5f) + 0.002f, boxY, 0.004f, boxH, highlightR, highlightG, highlightB, 255);
            DrawText(text, boxX - (boxW * 0.5f) + 0.009f, boxY - 0.0115f, 0.30f, 245, 245, 248, 255);
        }

        private void DrawIdleHint()
        {
            if (!_showHints || !IsPedUsable(_nearbyTarget))
            {
                return;
            }

            DrawLeftMiddleHintBox(
                "Press ~y~" + _interactionKey + "~s~ to interact with NPC",
                255, 205, 65);
        }

        private void DrawActiveHint()
        {
            if (!_showHints)
            {
                return;
            }

            if (_activeAction != ActiveAction.None)
            {
                DrawLeftMiddleHintBox(
                    "Action: ~b~" + _activeActionName + "~s~ | ~y~" + _stopKey + "~s~ stop | ~y~" + _interactionKey + "~s~ menu",
                    95, 195, 255);
            }
            else
            {
                DrawLeftMiddleHintBox(
                    "~y~" + _interactionKey + "~s~ menu | ~y~" + _stopKey + "~s~ clear | Release NPC to end",
                    95, 225, 165);
            }
        }

        private void StartInteraction()
        {
            Ped player = Game.Player.Character;
            if (!IsPedUsable(player) || player.IsDead)
            {
                return;
            }

            if (player.IsInVehicle())
            {
                GTA.UI.Screen.ShowSubtitle("Leave your vehicle before starting an interaction.", 2500);
                return;
            }

            Ped target = FindNearestSelectablePed(player.Position, _interactionRadius, null);
            if (!IsPedUsable(target))
            {
                GTA.UI.Screen.ShowSubtitle("No suitable NPC is close enough.", 2200);
                return;
            }

            _selectedPed = target;
            _selectedOriginalRelationshipGroup = Function.Call<int>(
                Hash.GET_PED_RELATIONSHIP_GROUP_HASH,
                _selectedPed.Handle);
            _interactionActive = true;
            _activeAction = ActiveAction.None;
            _activeActionName = "None";

            PrepareSelectedPedForInteraction();
            FaceEntities(player, _selectedPed, 800);

            _menuPool.HideAll();
            _mainMenu.Visible = true;

            Reply("Hello. Choose an activity.");
        }

        private void PrepareSelectedPedForInteraction()
        {
            if (!IsPedUsable(_selectedPed))
            {
                return;
            }

            _selectedPed.IsPersistent = true;
            _selectedPed.AlwaysKeepTask = true;
            _selectedPed.BlockPermanentEvents = true;

            Function.Call(Hash.CLEAR_PED_TASKS, _selectedPed.Handle);
            Function.Call(Hash.TASK_STAND_STILL, _selectedPed.Handle, -1);
        }

        private Ped FindNearestSelectablePed(Vector3 center, float radius, Ped excludedPed)
        {
            Ped player = Game.Player.Character;
            Ped[] nearby = World.GetNearbyPeds(center, radius);

            Ped nearest = null;
            float bestDistanceSquared = radius * radius;

            foreach (Ped ped in nearby)
            {
                if (!IsSelectablePed(ped, player))
                {
                    continue;
                }

                if (IsPedUsable(excludedPed) && ped.Handle == excludedPed.Handle)
                {
                    continue;
                }

                float distanceSquared = ped.Position.DistanceToSquared(center);
                if (distanceSquared >= bestDistanceSquared)
                {
                    continue;
                }

                nearest = ped;
                bestDistanceSquared = distanceSquared;
            }

            return nearest;
        }
        private bool IsSelectablePed(Ped ped, Ped player)
        {
            if (!IsPedUsable(ped) || !IsPedUsable(player))
            {
                return false;
            }

            if (ped.Handle == player.Handle || ped.IsDead || !ped.IsHuman || ped.IsInVehicle())
            {
                return false;
            }

            // v8: fleeing/injured ambient peds can still be selected; StartInteraction
            // clears their current task before opening the menu. This makes selection
            // much less restrictive without touching dead/non-human peds.

            if (Function.Call<bool>(Hash.IS_ENTITY_A_MISSION_ENTITY, ped.Handle))
            {
                // Trainer/add-on peds are often marked as mission entities even in free roam.
                // Allow those when configured, but protect actual mission peds while a
                // mission flag is active.
                if (!_allowScriptedPeds || Function.Call<bool>(Hash.GET_MISSION_FLAG))
                {
                    return false;
                }
            }

            if (!_allowPolice)
            {
                int pedType = Function.Call<int>(Hash.GET_PED_TYPE, ped.Handle);
                if (pedType == 6)
                {
                    return false;
                }
            }

            if (!_allowPedsInCombat && Function.Call<bool>(Hash.IS_PED_IN_COMBAT, ped.Handle, 0))
            {
                return false;
            }

            return true;
        }

        private static bool IsPedUsable(Ped ped)
        {
            return ped != null && ped.Exists();
        }

        private static bool IsEntityUsable(Entity entity)
        {
            return entity != null && entity.Exists();
        }

        private bool IsAnyMenuVisible()
        {
            return _mainMenu.Visible || _actionsMenu.Visible || _commandsMenu.Visible || _idlesMenu.Visible || _togetherMenu.Visible || _reactionsMenu.Visible || _punishmentsMenu.Visible;
        }

        private static bool RequiresPlayerOnFoot(ActiveAction action)
        {
            switch (action)
            {
                case ActiveAction.Carry:
                case ActiveAction.Hug:
                case ActiveAction.Piggyback:
                case ActiveAction.RestTogether:
                case ActiveAction.Handshake:
                case ActiveAction.SideBySideWalk:
                case ActiveAction.ArmInArmWalk:
                case ActiveAction.DanceTogether:
                case ActiveAction.ViewTogether:
                case ActiveAction.PunishmentSlaps:
                    return true;

                default:
                    return false;
            }
        }

        private static bool AllowsRemoteTarget(ActiveAction action)
        {
            return action == ActiveAction.WalkWaypoint;
        }

        private static bool ActionUsesSecondaryPed(ActiveAction action)
        {
            return action == ActiveAction.FightNearby ||
                   action == ActiveAction.AssignedBodyguard;
        }

        private static bool IsAttachmentAction(ActiveAction action)
        {
            return action == ActiveAction.Carry ||
                   action == ActiveAction.Piggyback;
        }
        private static void ResetCombatOverrides(Ped ped)
        {
            if (!IsPedUsable(ped))
            {
                return;
            }

            Function.Call(Hash.SET_PED_NEVER_LEAVES_GROUP, ped.Handle, false);
            Function.Call(Hash.SET_PED_COMBAT_ATTRIBUTES, ped.Handle, 5, false);
            Function.Call(Hash.SET_PED_COMBAT_ATTRIBUTES, ped.Handle, 46, false);
            Function.Call(Hash.SET_PED_COMBAT_ABILITY, ped.Handle, 1);
            Function.Call(Hash.SET_PED_COMBAT_RANGE, ped.Handle, 1);
            Function.Call(Hash.SET_CAN_ATTACK_FRIENDLY, ped.Handle, false, false);
            Function.Call(Hash.STOP_PED_SPEAKING, ped.Handle, false);
        }

        private void RestoreSelectedRelationship()
        {
            if (!IsPedUsable(_selectedPed))
            {
                return;
            }

            if (_selectedOriginalRelationshipGroup != 0)
            {
                Function.Call(
                    Hash.SET_PED_RELATIONSHIP_GROUP_HASH,
                    _selectedPed.Handle,
                    _selectedOriginalRelationshipGroup);
            }
        }


        private void PlaceSelectedNearPlayer()
        {
            Ped player = Game.Player.Character;
            if (!IsPedUsable(player) || !IsPedUsable(_selectedPed) || _selectedPed.IsDead)
            {
                return;
            }

            Vector3 safePosition = player.GetOffsetPosition(new Vector3(0.95f, 0.35f, 0.10f));
            SetEntityPosition(_selectedPed, safePosition, player.Heading);
        }

        private bool BeginAction(ActiveAction action, string name, bool controlPlayer = false)
        {
            if (!IsPedUsable(_selectedPed) || _selectedPed.IsDead)
            {
                EndInteraction(false);
                return false;
            }

            StopCurrentAction(false, false);

            _activeAction = action;
            _activeActionName = name;
            _playerTaskControlled = controlPlayer;
            _actionStartedAt = Game.GameTime;
            _nextMaintainAt = 0;
            _nextMovementRefreshAt = 0;
            _actionEndAt = 0;
            _nextDistractionSpeechAt = 0;
            _nextEatReplayAt = 0;
            _vehicleStageDeadline = 0;
            _commandVehicleSeat = -2;
            _guardTargetHandle = 0;
            _nextPunishmentStepAt = 0;
            _punishmentStep = 0;
            _punishmentDownPhase = false;
            _punishmentStartupCheckAt = 0;
            _punishmentFallbackAttempted = false;
            _lastMovementPosition = _selectedPed.Position;

            _menuPool.HideAll();
            return true;
        }

        private void StopCurrentActionFromMenu()
        {
            StopCurrentAction(true, true);
        }

        private void StopCurrentAction(bool reopenMenu, bool showMessage)
        {
            if (!_interactionActive)
            {
                return;
            }

            ActiveAction previous = _activeAction;
            string previousName = _activeActionName;
            bool attachmentAction = IsAttachmentAction(previous);

            StopKnownAnimations(previous);
            CleanupCommandVehicle(previous);
            CleanupAttachments();
            CleanupSecondaryPed();

            Ped player = Game.Player.Character;
            if (IsPedUsable(player))
            {
                Function.Call(Hash.CLEAR_PED_SECONDARY_TASK, player.Handle);

                if (_playerTaskControlled)
                {
                    Function.Call(Hash.CLEAR_PED_TASKS, player.Handle);
                    Function.Call(Hash.CLEAR_PED_TASKS_IMMEDIATELY, player.Handle);
                }

                Function.Call(Hash.SET_ENTITY_COLLISION, player.Handle, true, true);
                Function.Call(Hash.FREEZE_ENTITY_POSITION, player.Handle, false);
            }

            if (IsPedUsable(_selectedPed))
            {
                Function.Call(Hash.CLEAR_PED_SECONDARY_TASK, _selectedPed.Handle);
                Function.Call(Hash.CLEAR_PED_TASKS, _selectedPed.Handle);

                if (attachmentAction ||
                    previous == ActiveAction.HoldUp ||
                    previous == ActiveAction.Dance)
                {
                    Function.Call(Hash.CLEAR_PED_TASKS_IMMEDIATELY, _selectedPed.Handle);
                }

                Function.Call(Hash.SET_ENTITY_COLLISION, _selectedPed.Handle, true, true);
                Function.Call(Hash.FREEZE_ENTITY_POSITION, _selectedPed.Handle, false);
                Function.Call(Hash.SET_PED_CAN_RAGDOLL, _selectedPed.Handle, true);
                Function.Call(Hash.REMOVE_PED_FROM_GROUP, _selectedPed.Handle);
                ResetCombatOverrides(_selectedPed);
                RestoreSelectedRelationship();
            }

            CleanupProps();

            if (attachmentAction)
            {
                PlaceSelectedNearPlayer();
            }

            if (IsPedUsable(_selectedPed) && !_selectedPed.IsDead)
            {
                _selectedPed.BlockPermanentEvents = true;
                _selectedPed.AlwaysKeepTask = true;
                Function.Call(Hash.TASK_STAND_STILL, _selectedPed.Handle, -1);
                FaceEntities(player, _selectedPed, 500);
            }

            _activeAction = ActiveAction.None;
            _activeActionName = "None";
            _playerTaskControlled = false;
            _actionStartedAt = 0;
            _actionEndAt = 0;
            _nextDistractionSpeechAt = 0;
            _nextEatReplayAt = 0;
            _nextMovementRefreshAt = 0;
            _vehicleStageDeadline = 0;
            _commandVehicleSeat = -2;
            _guardTargetHandle = 0;
            _nextPunishmentStepAt = 0;
            _punishmentStep = 0;
            _punishmentDownPhase = false;
            _punishmentStartupCheckAt = 0;
            _punishmentFallbackAttempted = false;
            _waypointPosition = Vector3.Zero;
            _lastMovementPosition = Vector3.Zero;

            if (showMessage && previous != ActiveAction.None)
            {
                GTA.UI.Screen.ShowSubtitle("Stopped: " + previousName, 1800);
            }

            if (reopenMenu && IsPedUsable(_selectedPed) && !_selectedPed.IsDead)
            {
                _menuPool.HideAll();
                _mainMenu.Visible = true;
            }
        }
        private void CleanupAttachments()
        {
            Ped player = Game.Player.Character;

            if (_selectedWasAttached && IsPedUsable(_selectedPed))
            {
                _selectedPed.Detach();
            }

            if (_selectedCollisionDisabled && IsPedUsable(_selectedPed))
            {
                Function.Call(Hash.SET_ENTITY_COLLISION, _selectedPed.Handle, true, true);
            }

            if (_selectedPositionFrozen && IsPedUsable(_selectedPed))
            {
                Function.Call(Hash.FREEZE_ENTITY_POSITION, _selectedPed.Handle, false);
            }

            if (IsPedUsable(player))
            {
                Function.Call(Hash.SET_ENTITY_COLLISION, player.Handle, true, true);

                if (_playerPositionFrozen)
                {
                    Function.Call(Hash.FREEZE_ENTITY_POSITION, player.Handle, false);
                }
            }

            _selectedWasAttached = false;
            _selectedCollisionDisabled = false;
            _selectedPositionFrozen = false;
            _playerPositionFrozen = false;
        }

        private void CleanupProps()
        {
            foreach (Prop prop in _spawnedProps.ToArray())
            {
                try
                {
                    if (IsEntityUsable(prop))
                    {
                        prop.Delete();
                    }
                }
                catch (Exception ex)
                {
                    Log("Prop cleanup error: " + ex.Message);
                }
            }

            _spawnedProps.Clear();
        }
        private void CleanupSecondaryPed()
        {
            if (!IsPedUsable(_secondaryPed))
            {
                _secondaryPed = null;
                return;
            }

            Function.Call(Hash.CLEAR_PED_TASKS, _secondaryPed.Handle);
            Function.Call(Hash.REMOVE_PED_FROM_GROUP, _secondaryPed.Handle);
            Function.Call(Hash.SET_ENTITY_COLLISION, _secondaryPed.Handle, true, true);
            ResetCombatOverrides(_secondaryPed);
            if (_secondaryOriginalRelationshipGroup != 0)
            {
                Function.Call(
                    Hash.SET_PED_RELATIONSHIP_GROUP_HASH,
                    _secondaryPed.Handle,
                    _secondaryOriginalRelationshipGroup);
            }

            _secondaryPed.BlockPermanentEvents = false;
            _secondaryPed.AlwaysKeepTask = false;

            if (!_secondaryPed.IsDead)
            {
                Function.Call(Hash.TASK_WANDER_STANDARD, _secondaryPed.Handle, 10.0f, 10);
            }

            _secondaryPed.MarkAsNoLongerNeeded();
            _secondaryPed = null;
            _secondaryOriginalRelationshipGroup = 0;
        }

        private void CleanupCommandVehicle(ActiveAction previous)
        {
            _commandVehicle = null;
            _vehicleStageDeadline = 0;
            _commandVehicleSeat = -2;
        }

        private void ReleaseNpcFromMenu()
        {
            EndInteraction(true);
        }
        private void EndInteraction(bool showMessage)
        {
            if (!_interactionActive)
            {
                return;
            }

            StopCurrentAction(false, false);
            _menuPool.HideAll();

            if (IsPedUsable(_selectedPed))
            {
                Function.Call(Hash.CLEAR_PED_SECONDARY_TASK, _selectedPed.Handle);
                Function.Call(Hash.CLEAR_PED_TASKS, _selectedPed.Handle);
                Function.Call(Hash.REMOVE_PED_FROM_GROUP, _selectedPed.Handle);
                Function.Call(Hash.SET_ENTITY_COLLISION, _selectedPed.Handle, true, true);
                Function.Call(Hash.FREEZE_ENTITY_POSITION, _selectedPed.Handle, false);
                Function.Call(Hash.SET_PED_CAN_RAGDOLL, _selectedPed.Handle, true);
                ResetCombatOverrides(_selectedPed);
                RestoreSelectedRelationship();

                _selectedPed.BlockPermanentEvents = false;
                _selectedPed.AlwaysKeepTask = false;

                if (!_selectedPed.IsDead)
                {
                    Function.Call(Hash.TASK_WANDER_STANDARD, _selectedPed.Handle, 10.0f, 10);
                }

                _selectedPed.MarkAsNoLongerNeeded();
            }

            _selectedPed = null;
            _nearbyTarget = null;
            _selectedOriginalRelationshipGroup = 0;
            _secondaryOriginalRelationshipGroup = 0;
            _interactionActive = false;
            _activeAction = ActiveAction.None;
            _activeActionName = "None";

            if (showMessage)
            {
                GTA.UI.Screen.ShowSubtitle("NPC released.", 1600);
            }
        }

        private void MaintainActiveAction(Ped player)
        {
            if (_activeAction == ActiveAction.None)
            {
                return;
            }

            if (Game.GameTime < _nextMaintainAt)
            {
                return;
            }

            _nextMaintainAt = Game.GameTime + MaintainIntervalMs;

            switch (_activeAction)
            {
                case ActiveAction.FightNearby:
                    MaintainFightNearby();
                    break;

                case ActiveAction.WalkWaypoint:
                    MaintainWalkWaypoint();
                    break;

                case ActiveAction.FollowPlayer:
                    MaintainFollowPlayer(player);
                    break;

                case ActiveAction.GuardFollow:
                    MaintainGuardFollow(player);
                    break;

                case ActiveAction.ComeHere:
                    MaintainComeHere(player);
                    break;

                case ActiveAction.EnterVehicle:
                    MaintainEnterVehicle();
                    break;

                case ActiveAction.Distraction:
                    MaintainDistraction();
                    break;

                case ActiveAction.AssignedBodyguard:
                    MaintainAssignedBodyguard();
                    break;

                case ActiveAction.Eat:
                    MaintainEating();
                    break;

                case ActiveAction.SideBySideWalk:
                    MaintainSideBySideWalk(player, false);
                    break;

                case ActiveAction.ArmInArmWalk:
                    MaintainSideBySideWalk(player, true);
                    break;

                case ActiveAction.PunishmentSlaps:
                    MaintainPunishmentSlaps();
                    break;

                case ActiveAction.PunishmentEarSquats:
                    MaintainPunishmentEarSquats();
                    break;

                case ActiveAction.PunishmentPushUps:
                case ActiveAction.PunishmentSitUps:
                case ActiveAction.PunishmentRunInPlace:
                case ActiveAction.PunishmentDance:
                    MaintainPunishmentFallback();
                    break;

                default:
                    // Static scenarios and looping animation clips are started
                    // once. Reissuing them causes visible stand/sit/lie loops.
                    break;
            }
        }

        // ---------------- Actions ----------------

        private void CarryNpc()
        {
            if (!_enableCarry)
            {
                GTA.UI.Screen.ShowSubtitle("Carry is disabled in NPCInteractionMod.ini.", 2200);
                return;
            }

            if (!BeginAction(ActiveAction.Carry, "Carry NPC", true))
            {
                return;
            }

            Ped player = Game.Player.Character;
            Function.Call(Hash.SET_ENTITY_COLLISION, _selectedPed.Handle, false, false);
            _selectedCollisionDisabled = true;

            AttachEntity(
                _selectedPed,
                player,
                0,
                new Vector3(_carryOffsetX, _carryOffsetY, _carryOffsetZ),
                new Vector3(0.0f, 0.0f, 90.0f));
            _selectedWasAttached = true;

            PlayAnimation(player, "missfinale_c2mcs_1", "fin_c2_mcs_1_camman", -1, 49);
            PlayAnimation(_selectedPed, "nm", "firemans_carry", -1, 33);
            Reply("Carry started. Press X to put the NPC down.");
        }

        private void LieDown()
        {
            if (!BeginAction(ActiveAction.LieDown, "Lie Down"))
            {
                return;
            }

            StartScenario(_selectedPed, "WORLD_HUMAN_SUNBATHE_BACK");
            Reply("The NPC will smoothly lie down and stay there until X.");
        }

        private void SitOnGround()
        {
            if (!BeginAction(ActiveAction.SitGround, "Sit on Ground"))
            {
                return;
            }

            StartScenario(_selectedPed, "WORLD_HUMAN_PICNIC");
            Reply("The NPC will sit once and remain seated until X.");
        }

        private void FriendlyGreeting()
        {
            if (!BeginAction(ActiveAction.Handshake, "Friendly Greeting", true))
            {
                return;
            }

            PositionPairFacingEachOther(0.85f);
            if (!PlayPairAnimation("mp_ped_interaction", "handshake_guy_a", "handshake_guy_b", 2800, false))
            {
                GTA.UI.Screen.ShowSubtitle("Greeting animation is unavailable on this game build.", 2400);
                StopCurrentAction(true, false);
                return;
            }
            _actionEndAt = Game.GameTime + 3100;
            Reply("Nice to meet you.");
        }

        private void Kneel()
        {
            if (!BeginAction(ActiveAction.Kneel, "Apologize / Kneel"))
            {
                return;
            }

            if (!PlayAnimation(
                _selectedPed,
                "random@arrests",
                "kneeling_arrest_idle",
                -1,
                1))
            {
                StopCurrentAction(true, false);
                return;
            }

            Reply("The NPC will kneel without restarting until X.");
        }

        private void FriendlyHug()
        {
            if (!BeginAction(ActiveAction.Hug, "Friendly Hug", true))
            {
                return;
            }

            Ped player = Game.Player.Character;
            PositionPairFacingEachOther(1.02f);

            // Paired hug clips contain small root movement. Freeze both roots for
            // this short one-shot so the characters do not slide through each other.
            Function.Call(Hash.FREEZE_ENTITY_POSITION, player.Handle, true);
            Function.Call(Hash.FREEZE_ENTITY_POSITION, _selectedPed.Handle, true);
            _playerPositionFrozen = true;
            _selectedPositionFrozen = true;

            Function.Call(Hash.SET_ENTITY_COLLISION, _selectedPed.Handle, false, false);
            _selectedCollisionDisabled = true;

            bool started = PlayPairAnimation(
                "mp_ped_interaction",
                "hugs_guy_a",
                "hugs_guy_b",
                2850,
                false);

            if (!started)
            {
                GTA.UI.Screen.ShowSubtitle(
                    "Hug animation is unavailable on this game build.",
                    2400);
                StopCurrentAction(true, false);
                return;
            }

            _actionEndAt = Game.GameTime + 3150;
            Reply("Friendly hug.");
        }

        private void Piggyback()
        {
            if (!_enablePiggyback)
            {
                GTA.UI.Screen.ShowSubtitle("Piggyback is disabled in NPCInteractionMod.ini.", 2200);
                return;
            }

            if (!BeginAction(ActiveAction.Piggyback, "Piggyback", true))
            {
                return;
            }

            Ped player = Game.Player.Character;
            Function.Call(Hash.SET_ENTITY_COLLISION, _selectedPed.Handle, false, false);
            _selectedCollisionDisabled = true;

            AttachEntity(
                _selectedPed,
                player,
                0,
                new Vector3(0.0f, _piggybackOffsetY, _piggybackOffsetZ),
                Vector3.Zero);
            _selectedWasAttached = true;

            bool playerStarted = PlayAnimation(
                player,
                "anim@arena@celeb@flat@paired@no_props@",
                "piggyback_c_player_a",
                -1,
                49);

            bool npcStarted = PlayAnimation(
                _selectedPed,
                "anim@arena@celeb@flat@paired@no_props@",
                "piggyback_c_player_b",
                -1,
                33);

            if (!playerStarted || !npcStarted)
            {
                StopCurrentAction(true, false);
                return;
            }

            Reply("Piggyback started. X fully clears both characters.");
        }

        // ---------------- Commands ----------------

        private void FollowPlayer()
        {
            if (!BeginAction(ActiveAction.FollowPlayer, "Follow Player"))
            {
                return;
            }

            _selectedPed.BlockPermanentEvents = true;
            IssueFollowTask(Game.Player.Character, 0.65f, -1.45f);
            Reply("I will follow you until X is pressed.");
        }

        private void MaintainFollowPlayer(Ped player)
        {
            if (!IsPedUsable(player) ||
                !IsPedUsable(_selectedPed) ||
                _selectedPed.IsDead)
            {
                return;
            }

            float distanceSquared =
                _selectedPed.Position.DistanceToSquared(player.Position);

            if (_nextMovementRefreshAt == 0 ||
                (distanceSquared > FollowRefreshDistance * FollowRefreshDistance &&
                 Game.GameTime >= _nextMovementRefreshAt))
            {
                IssueFollowTask(player, 0.65f, -1.45f);
            }
        }

        private void StayHere()
        {
            if (!BeginAction(ActiveAction.StayHere, "Stay Here"))
            {
                return;
            }

            _selectedPed.BlockPermanentEvents = true;
            Function.Call(Hash.TASK_STAND_STILL, _selectedPed.Handle, -1);
            Reply("I will stay here until X is pressed.");
        }

        private void ComeHere()
        {
            if (!BeginAction(ActiveAction.ComeHere, "Come Here"))
            {
                return;
            }

            _selectedPed.BlockPermanentEvents = true;
            IssueComeHereTask(Game.Player.Character);
            Reply("I am coming to you.");
        }

        private void IssueComeHereTask(Ped player)
        {
            if (!IsPedUsable(player) || !IsPedUsable(_selectedPed))
            {
                return;
            }

            _nextMovementRefreshAt = Game.GameTime + MovementRefreshIntervalMs;
            Function.Call(
                Hash.TASK_FOLLOW_TO_OFFSET_OF_ENTITY,
                _selectedPed.Handle,
                player.Handle,
                0.0f,
                -1.15f,
                0.0f,
                1.25f,
                -1,
                1.0f,
                true);
        }

        private void MaintainComeHere(Ped player)
        {
            if (!IsPedUsable(player) ||
                !IsPedUsable(_selectedPed) ||
                _selectedPed.IsDead)
            {
                return;
            }

            float distanceSquared =
                _selectedPed.Position.DistanceToSquared(player.Position);

            if (distanceSquared <= 2.25f)
            {
                Function.Call(Hash.CLEAR_PED_TASKS, _selectedPed.Handle);
                Function.Call(Hash.TASK_STAND_STILL, _selectedPed.Handle, -1);
                FaceEntities(player, _selectedPed, 500);

                _activeAction = ActiveAction.None;
                _activeActionName = "None";
                _nextMovementRefreshAt = 0;

                GTA.UI.Screen.ShowSubtitle("NPC arrived.", 1500);
                _menuPool.HideAll();
                _mainMenu.Visible = true;
                return;
            }

            if (Game.GameTime >= _nextMovementRefreshAt)
            {
                IssueComeHereTask(player);
            }
        }

        private void LookAtPlayer()
        {
            if (!BeginAction(ActiveAction.LookAtPlayer, "Look at Player"))
            {
                return;
            }

            Ped player = Game.Player.Character;
            _selectedPed.BlockPermanentEvents = true;

            Function.Call(Hash.TASK_STAND_STILL, _selectedPed.Handle, -1);
            Function.Call(
                Hash.TASK_TURN_PED_TO_FACE_ENTITY,
                _selectedPed.Handle,
                player.Handle,
                900);
            Function.Call(
                Hash.TASK_LOOK_AT_ENTITY,
                _selectedPed.Handle,
                player.Handle,
                -1,
                2048,
                3);

            Reply("The NPC will keep looking at you until X.");
        }

        private void EnterNearestVehicle()
        {
            if (_selectedPed.IsInVehicle())
            {
                GTA.UI.Screen.ShowSubtitle("The NPC is already inside a vehicle.", 2200);
                return;
            }

            int seat;
            Vehicle vehicle = FindVehicleWithFreePassengerSeat(
                _selectedPed.Position,
                VehicleSearchRadius,
                out seat);

            if (!IsEntityUsable(vehicle) || seat < 0)
            {
                GTA.UI.Screen.ShowSubtitle(
                    "No nearby vehicle has a free passenger seat.",
                    2500);
                return;
            }

            if (!BeginAction(ActiveAction.EnterVehicle, "Enter Nearest Vehicle"))
            {
                return;
            }

            _commandVehicle = vehicle;
            _commandVehicleSeat = seat;
            _vehicleStageDeadline = Game.GameTime + 15000;
            _selectedPed.BlockPermanentEvents = false;

            Function.Call(
                Hash.TASK_ENTER_VEHICLE,
                _selectedPed.Handle,
                _commandVehicle.Handle,
                15000,
                _commandVehicleSeat,
                1.6f,
                1,
                0);

            Reply("The NPC is entering a passenger seat.");
        }

        private Vehicle FindVehicleWithFreePassengerSeat(
            Vector3 center,
            float radius,
            out int seat)
        {
            seat = -2;
            Ped player = Game.Player.Character;

            if (IsPedUsable(player) && player.IsInVehicle())
            {
                Vehicle current = player.CurrentVehicle;
                int currentSeat = FindFreePassengerSeat(current);

                if (IsEntityUsable(current) && currentSeat >= 0)
                {
                    seat = currentSeat;
                    return current;
                }
            }

            Vehicle nearest = null;
            float bestDistanceSquared = radius * radius;

            foreach (Vehicle vehicle in World.GetNearbyVehicles(center, radius))
            {
                if (!IsEntityUsable(vehicle) || vehicle.Health <= 0)
                {
                    continue;
                }

                int freeSeat = FindFreePassengerSeat(vehicle);
                if (freeSeat < 0)
                {
                    continue;
                }

                float distanceSquared =
                    vehicle.Position.DistanceToSquared(center);

                if (distanceSquared >= bestDistanceSquared)
                {
                    continue;
                }

                nearest = vehicle;
                seat = freeSeat;
                bestDistanceSquared = distanceSquared;
            }

            return nearest;
        }

        private static int FindFreePassengerSeat(Vehicle vehicle)
        {
            if (!IsEntityUsable(vehicle))
            {
                return -2;
            }

            // GTA passenger seats normally begin at 0. Checking a small fixed
            // range is compatible with common cars, vans, and SUVs.
            for (int seat = 0; seat <= 6; seat++)
            {
                bool free = Function.Call<bool>(
                    Hash.IS_VEHICLE_SEAT_FREE,
                    vehicle.Handle,
                    seat,
                    false);

                if (free)
                {
                    return seat;
                }
            }

            return -2;
        }

        private void MaintainEnterVehicle()
        {
            if (!IsPedUsable(_selectedPed) ||
                _selectedPed.IsDead ||
                !IsEntityUsable(_commandVehicle))
            {
                StopCurrentAction(true, false);
                return;
            }

            bool inside = Function.Call<bool>(
                Hash.IS_PED_IN_VEHICLE,
                _selectedPed.Handle,
                _commandVehicle.Handle,
                false);

            if (inside)
            {
                _activeAction = ActiveAction.None;
                _activeActionName = "None";
                _commandVehicle = null;
                _commandVehicleSeat = -2;
                _vehicleStageDeadline = 0;

                GTA.UI.Screen.ShowSubtitle("NPC entered the vehicle.", 1600);
                _menuPool.HideAll();
                _mainMenu.Visible = true;
                return;
            }

            if (Game.GameTime >= _vehicleStageDeadline)
            {
                GTA.UI.Screen.ShowSubtitle(
                    "The NPC could not reach the vehicle door.",
                    2400);
                StopCurrentAction(true, false);
            }
        }

        private void ExitVehicle()
        {
            if (!IsPedUsable(_selectedPed) || !_selectedPed.IsInVehicle())
            {
                GTA.UI.Screen.ShowSubtitle("The NPC is not inside a vehicle.", 2200);
                return;
            }

            StopCurrentAction(false, false);

            Vehicle vehicle = _selectedPed.CurrentVehicle;
            if (!IsEntityUsable(vehicle))
            {
                GTA.UI.Screen.ShowSubtitle("Vehicle is unavailable.", 1800);
                _mainMenu.Visible = true;
                return;
            }

            _selectedPed.BlockPermanentEvents = false;
            Function.Call(
                Hash.TASK_LEAVE_VEHICLE,
                _selectedPed.Handle,
                vehicle.Handle,
                0);

            GTA.UI.Screen.ShowSubtitle("NPC is leaving the vehicle.", 1600);
            _menuPool.HideAll();
            _mainMenu.Visible = true;
        }

        private void FleeFromPlayer()
        {
            if (!IsPedUsable(_selectedPed))
            {
                return;
            }

            StopCurrentAction(false, false);
            Ped player = Game.Player.Character;

            _selectedPed.BlockPermanentEvents = false;
            _selectedPed.AlwaysKeepTask = true;
            Function.Call(
                Hash.TASK_REACT_AND_FLEE_PED,
                _selectedPed.Handle,
                player.Handle);
            Function.Call(Hash.SET_PED_KEEP_TASK, _selectedPed.Handle, true);

            ReleaseSelectedKeepingTask("NPC fled from the player.");
        }

        private void WanderAround()
        {
            if (!IsPedUsable(_selectedPed))
            {
                return;
            }

            StopCurrentAction(false, false);

            _selectedPed.BlockPermanentEvents = false;
            _selectedPed.AlwaysKeepTask = true;
            Function.Call(
                Hash.TASK_WANDER_STANDARD,
                _selectedPed.Handle,
                10.0f,
                10);
            Function.Call(Hash.SET_PED_KEEP_TASK, _selectedPed.Handle, true);

            ReleaseSelectedKeepingTask("NPC returned to normal wandering.");
        }

        private void ReleaseSelectedKeepingTask(string message)
        {
            _menuPool.HideAll();

            if (IsPedUsable(_selectedPed))
            {
                _selectedPed.IsPersistent = false;
                _selectedPed.MarkAsNoLongerNeeded();
            }

            _selectedPed = null;
            _nearbyTarget = null;
            _selectedOriginalRelationshipGroup = 0;
            _secondaryOriginalRelationshipGroup = 0;
            _interactionActive = false;
            _activeAction = ActiveAction.None;
            _activeActionName = "None";
            _commandVehicle = null;
            _secondaryPed = null;

            GTA.UI.Screen.ShowSubtitle(message, 1800);
        }




        private void MaintainFightNearby()
        {
            if (!IsPedUsable(_selectedPed) ||
                _selectedPed.IsDead ||
                !IsPedUsable(_secondaryPed) ||
                _secondaryPed.IsDead)
            {
                StopCurrentAction(true, false);
                return;
            }

            if (Game.GameTime - _actionStartedAt < 2500)
            {
                return;
            }

            bool selectedFighting = Function.Call<bool>(
                Hash.IS_PED_IN_COMBAT,
                _selectedPed.Handle,
                _secondaryPed.Handle);

            bool secondaryFighting = Function.Call<bool>(
                Hash.IS_PED_IN_COMBAT,
                _secondaryPed.Handle,
                _selectedPed.Handle);

            if (!selectedFighting && !secondaryFighting)
            {
                GTA.UI.Screen.ShowSubtitle("The fight ended.", 1600);
                StopCurrentAction(true, false);
            }
        }

        private void MaintainWalkWaypoint()
        {
            if (!IsPedUsable(_selectedPed) || _selectedPed.IsDead)
            {
                StopCurrentAction(true, false);
                return;
            }

            float arrivalDistanceSquared = WaypointArrivalRadius * WaypointArrivalRadius;
            if (_selectedPed.Position.DistanceToSquared(_waypointPosition) <= arrivalDistanceSquared)
            {
                string completed = _activeActionName;

                // The target may be far from the player, so release it at the
                // destination instead of opening a remote interaction menu.
                EndInteraction(false);
                GTA.UI.Screen.ShowSubtitle(completed + " completed. NPC released.", 1900);
                return;
            }

            if (Game.GameTime < _nextMovementRefreshAt)
            {
                return;
            }

            float movedSquared = _selectedPed.Position.DistanceToSquared(_lastMovementPosition);
            _lastMovementPosition = _selectedPed.Position;
            _nextMovementRefreshAt = Game.GameTime + MovementRefreshIntervalMs;

            // Only reissue the navigation task if the ped appears stuck. Reissuing
            // every frame or every few hundred milliseconds restarts foot movement.
            if (movedSquared < 0.16f)
            {
                IssueWalkToWaypoint();
            }
        }

        private void IssueWalkToWaypoint()
        {
            if (!IsPedUsable(_selectedPed))
            {
                return;
            }

            Function.Call(
                Hash.TASK_FOLLOW_NAV_MESH_TO_COORD,
                _selectedPed.Handle,
                _waypointPosition.X,
                _waypointPosition.Y,
                _waypointPosition.Z,
                1.25f,
                -1,
                1.5f,
                0,
                0.0f);

            _nextMovementRefreshAt = Game.GameTime + MovementRefreshIntervalMs;
        }

        private void MaintainSideBySideWalk(Ped player, bool closeWalk)
        {
            if (!IsPedUsable(player) || !IsPedUsable(_selectedPed) || _selectedPed.IsDead)
            {
                return;
            }

            float desiredSide = closeWalk ? 0.48f : 0.78f;
            float refreshDistance = closeWalk ? 1.8f : 2.4f;
            float distanceSquared = _selectedPed.Position.DistanceToSquared(player.Position);

            bool neverIssued = _nextMovementRefreshAt == 0;
            if (!neverIssued &&
                (distanceSquared <= refreshDistance * refreshDistance ||
                 Game.GameTime < _nextMovementRefreshAt))
            {
                return;
            }

            _nextMovementRefreshAt = Game.GameTime + MovementRefreshIntervalMs;
            Function.Call(
                Hash.TASK_FOLLOW_TO_OFFSET_OF_ENTITY,
                _selectedPed.Handle,
                player.Handle,
                desiredSide,
                -0.10f,
                0.0f,
                1.1f,
                -1,
                0.65f,
                true);
        }

        private void FightNearbyNpc()
        {
            Ped target = FindNearestCombatTarget(
                _selectedPed.Position,
                SecondaryPedRadius,
                _selectedPed);

            if (!IsPedUsable(target))
            {
                GTA.UI.Screen.ShowSubtitle(
                    "No valid human NPC was found within 45 metres.",
                    2400);
                return;
            }

            if (!BeginAction(ActiveAction.FightNearby, "Fight Nearby NPC"))
            {
                return;
            }

            _secondaryPed = target;
            _secondaryOriginalRelationshipGroup = Function.Call<int>(
                Hash.GET_PED_RELATIONSHIP_GROUP_HASH,
                _secondaryPed.Handle);
            _secondaryPed.IsPersistent = true;
            _secondaryPed.AlwaysKeepTask = true;
            _secondaryPed.BlockPermanentEvents = false;
            _selectedPed.BlockPermanentEvents = false;

            Function.Call(Hash.SET_PED_COMBAT_ABILITY, _selectedPed.Handle, 2);
            Function.Call(Hash.SET_PED_COMBAT_ABILITY, _secondaryPed.Handle, 2);
            Function.Call(Hash.TASK_COMBAT_PED, _selectedPed.Handle, _secondaryPed.Handle, 0, 16);
            Function.Call(Hash.TASK_COMBAT_PED, _secondaryPed.Handle, _selectedPed.Handle, 0, 16);

            Reply("The nearby fight started. Press X to stop it.");
        }
        private void WalkToMapMarker()
        {
            Blip waypoint = World.WaypointBlip;
            if (waypoint == null || !waypoint.Exists())
            {
                GTA.UI.Screen.ShowSubtitle("Place a waypoint on the map first.", 2300);
                return;
            }

            if (!BeginAction(ActiveAction.WalkWaypoint, "Walk to Map Marker"))
            {
                return;
            }

            _waypointPosition = World.WaypointPosition;
            _lastMovementPosition = _selectedPed.Position;
            IssueWalkToWaypoint();
            Reply("I am walking to your map marker.");
        }

        private void GuardAndFollow()
        {
            if (!BeginAction(ActiveAction.GuardFollow, "Guard / Follow"))
            {
                return;
            }

            Ped player = Game.Player.Character;
            int group = Function.Call<int>(Hash.GET_PED_GROUP_INDEX, player.Handle);
            int playerRelationshipGroup = Function.Call<int>(
                Hash.GET_PED_RELATIONSHIP_GROUP_HASH,
                player.Handle);

            _selectedPed.BlockPermanentEvents = false;
            Function.Call(Hash.CLEAR_PED_TASKS, _selectedPed.Handle);
            Function.Call(Hash.SET_PED_AS_GROUP_MEMBER, _selectedPed.Handle, group);
            Function.Call(Hash.SET_PED_NEVER_LEAVES_GROUP, _selectedPed.Handle, true);
            Function.Call(Hash.SET_PED_COMBAT_ABILITY, _selectedPed.Handle, 2);
            Function.Call(Hash.SET_PED_COMBAT_RANGE, _selectedPed.Handle, 2);
            Function.Call(Hash.SET_PED_COMBAT_ATTRIBUTES, _selectedPed.Handle, 5, true);
            Function.Call(Hash.SET_PED_COMBAT_ATTRIBUTES, _selectedPed.Handle, 46, true);
            Function.Call(Hash.SET_CAN_ATTACK_FRIENDLY, _selectedPed.Handle, false, false);
            Function.Call(
                Hash.SET_PED_RELATIONSHIP_GROUP_HASH,
                _selectedPed.Handle,
                playerRelationshipGroup);

            if (_muteCompanionCombatVoice)
            {
                // Avoid wrong-gender combat barks on add-on/custom female peds.
                Function.Call(Hash.STOP_PED_SPEAKING, _selectedPed.Handle, true);
            }

            IssueFollowTask(player, 0.7f, -1.6f);
            Reply("The NPC follows you and attacks NPCs fighting you.");
        }

        private void MaintainGuardFollow(Ped player)
        {
            if (!IsPedUsable(_selectedPed) ||
                _selectedPed.IsDead ||
                !IsPedUsable(player))
            {
                return;
            }

            // Some ambient peds can retain a hostility event after nearby gunfire.
            // If the companion ever acquires the player as a combat target, cancel it
            // immediately and re-issue follow instead of allowing retaliation.
            if (Function.Call<bool>(Hash.IS_PED_IN_COMBAT, _selectedPed.Handle, player.Handle))
            {
                Function.Call(Hash.CLEAR_PED_TASKS, _selectedPed.Handle);
                _guardTargetHandle = 0;
                IssueFollowTask(player, 0.7f, -1.6f);
                return;
            }

            Function.Call(Hash.SET_CAN_ATTACK_FRIENDLY, _selectedPed.Handle, false, false);
            if (_muteCompanionCombatVoice)
            {
                Function.Call(Hash.STOP_PED_SPEAKING, _selectedPed.Handle, true);
            }

            Ped threat = FindThreatToPlayer(player, 30.0f);
            if (IsPedUsable(threat))
            {
                if (_guardTargetHandle != threat.Handle ||
                    !Function.Call<bool>(
                        Hash.IS_PED_IN_COMBAT,
                        _selectedPed.Handle,
                        threat.Handle))
                {
                    _guardTargetHandle = threat.Handle;
                    Function.Call(
                        Hash.TASK_COMBAT_PED,
                        _selectedPed.Handle,
                        threat.Handle,
                        0,
                        16);
                }

                return;
            }

            if (Function.Call<bool>(
                Hash.IS_PED_IN_COMBAT,
                _selectedPed.Handle,
                0))
            {
                return;
            }

            _guardTargetHandle = 0;
            float distanceSquared = _selectedPed.Position.DistanceToSquared(player.Position);
            if (_nextMovementRefreshAt == 0 ||
                (distanceSquared > FollowRefreshDistance * FollowRefreshDistance &&
                 Game.GameTime >= _nextMovementRefreshAt))
            {
                IssueFollowTask(player, 0.7f, -1.6f);
            }
        }

        private void HoldUpFreeze()
        {
            if (!BeginAction(ActiveAction.HoldUp, "Hold Up / Freeze"))
            {
                return;
            }

            _selectedPed.BlockPermanentEvents = true;
            if (!PlayAnimation(
                _selectedPed,
                "random@mugging3",
                "handsup_standing_base",
                -1,
                49))
            {
                StopCurrentAction(true, false);
                return;
            }

            Reply("Hands up is started once and remains active until X.");
        }

        private void CauseDistraction()
        {
            if (!BeginAction(ActiveAction.Distraction, "Cause Distraction"))
            {
                return;
            }

            _selectedPed.BlockPermanentEvents = true;
            if (!PlayDanceAnimation(_selectedPed))
            {
                StopCurrentAction(true, false);
                return;
            }

            _nextDistractionSpeechAt = 0;
            MaintainDistraction();
            Reply("The NPC will dance, shout, and draw nearby attention until X.");
        }

        private void AssignNearbyBodyguard()
        {
            Ped bodyguard = FindNearestSelectablePed(_selectedPed.Position, SecondaryPedRadius, _selectedPed);
            if (!IsPedUsable(bodyguard))
            {
                GTA.UI.Screen.ShowSubtitle("No second NPC is close enough to recruit.", 2300);
                return;
            }

            if (!BeginAction(ActiveAction.AssignedBodyguard, "Assigned Bodyguard"))
            {
                return;
            }

            _secondaryPed = bodyguard;
            _secondaryOriginalRelationshipGroup = Function.Call<int>(
                Hash.GET_PED_RELATIONSHIP_GROUP_HASH,
                _secondaryPed.Handle);
            _secondaryPed.IsPersistent = true;
            _secondaryPed.AlwaysKeepTask = true;
            _secondaryPed.BlockPermanentEvents = false;

            int protectedRelationshipGroup = Function.Call<int>(
                Hash.GET_PED_RELATIONSHIP_GROUP_HASH,
                _selectedPed.Handle);
            Function.Call(
                Hash.SET_PED_RELATIONSHIP_GROUP_HASH,
                _secondaryPed.Handle,
                protectedRelationshipGroup);
            Function.Call(Hash.SET_CAN_ATTACK_FRIENDLY, _secondaryPed.Handle, false, false);
            Function.Call(Hash.SET_PED_COMBAT_ABILITY, _secondaryPed.Handle, 2);
            Function.Call(Hash.SET_PED_COMBAT_RANGE, _secondaryPed.Handle, 2);
            Function.Call(Hash.SET_PED_COMBAT_ATTRIBUTES, _secondaryPed.Handle, 5, true);
            Function.Call(Hash.SET_PED_COMBAT_ATTRIBUTES, _secondaryPed.Handle, 46, true);
            if (_muteCompanionCombatVoice)
            {
                Function.Call(Hash.STOP_PED_SPEAKING, _secondaryPed.Handle, true);
            }

            MaintainAssignedBodyguard();
            Reply("A nearby NPC is now following as bodyguard. Press X to dismiss them.");
        }
        private void MaintainAssignedBodyguard()
        {
            if (!IsPedUsable(_secondaryPed) || _secondaryPed.IsDead ||
                !IsPedUsable(_selectedPed) || _selectedPed.IsDead)
            {
                StopCurrentAction(true, false);
                return;
            }

            if (Function.Call<bool>(Hash.IS_PED_IN_COMBAT, _secondaryPed.Handle, _selectedPed.Handle))
            {
                Function.Call(Hash.CLEAR_PED_TASKS, _secondaryPed.Handle);
            }

            Function.Call(Hash.SET_CAN_ATTACK_FRIENDLY, _secondaryPed.Handle, false, false);
            if (_muteCompanionCombatVoice)
            {
                Function.Call(Hash.STOP_PED_SPEAKING, _secondaryPed.Handle, true);
            }

            Ped attacker = FindPedFightingTarget(_selectedPed, 16.0f);
            if (IsPedUsable(attacker))
            {
                bool alreadyFighting = Function.Call<bool>(
                    Hash.IS_PED_IN_COMBAT,
                    _secondaryPed.Handle,
                    attacker.Handle);

                if (!alreadyFighting)
                {
                    Function.Call(Hash.TASK_COMBAT_PED, _secondaryPed.Handle, attacker.Handle, 0, 16);
                }

                return;
            }

            float distanceSquared = _secondaryPed.Position.DistanceToSquared(_selectedPed.Position);
            bool neverIssued = _nextMovementRefreshAt == 0;
            if (!neverIssued &&
                (distanceSquared <= FollowRefreshDistance * FollowRefreshDistance ||
                 Game.GameTime < _nextMovementRefreshAt))
            {
                return;
            }

            _nextMovementRefreshAt = Game.GameTime + MovementRefreshIntervalMs;
            Function.Call(
                Hash.TASK_FOLLOW_TO_OFFSET_OF_ENTITY,
                _secondaryPed.Handle,
                _selectedPed.Handle,
                0.8f,
                -1.1f,
                0.0f,
                1.35f,
                -1,
                1.0f,
                true);
        }

        private Ped FindPedFightingTarget(Ped target, float radius)
        {
            if (!IsPedUsable(target))
            {
                return null;
            }

            Ped[] nearby = World.GetNearbyPeds(target.Position, radius);
            foreach (Ped ped in nearby)
            {
                if (!IsPedUsable(ped) || ped.Handle == target.Handle)
                {
                    continue;
                }

                if (Function.Call<bool>(Hash.IS_PED_IN_COMBAT, ped.Handle, target.Handle))
                {
                    return ped;
                }
            }

            return null;
        }
        private void RandomizeOutfit()
        {
            if (!IsPedUsable(_selectedPed) || _selectedPed.IsDead)
            {
                return;
            }

            StopCurrentAction(false, false);
            Function.Call(Hash.SET_PED_RANDOM_COMPONENT_VARIATION, _selectedPed.Handle, 0);
            Reply("A compatible random outfit variation was applied.");

            _menuPool.HideAll();
            _mainMenu.Visible = true;
        }

        // ---------------- Idles ----------------

        private void PhoneRelaxIdle()
        {
            if (!BeginAction(ActiveAction.PhoneIdle, "Use Phone / Relax"))
            {
                return;
            }

            StartScenario(_selectedPed, "WORLD_HUMAN_STAND_MOBILE");
            Reply("Phone idle started. Press X to stop.");
        }

        private void SmokeCigarette()
        {
            if (!BeginAction(ActiveAction.Smoke, "Smoke Cigarette"))
            {
                return;
            }

            StartScenario(_selectedPed, "WORLD_HUMAN_SMOKING");
            Reply("Smoking started. Press X to stop.");
        }

        private void HaveDrink()
        {
            if (!BeginAction(ActiveAction.Drink, "Have a Drink"))
            {
                return;
            }

            StartScenario(_selectedPed, "WORLD_HUMAN_DRINKING");
            Reply("Drink idle started. Press X to stop.");
        }

        private void UseClipboard()
        {
            if (!BeginAction(ActiveAction.Clipboard, "Clipboard / Notes"))
            {
                return;
            }

            StartScenario(_selectedPed, "WORLD_HUMAN_CLIPBOARD");
            Reply("Clipboard idle started. Press X to stop.");
        }

        private void EnjoyView()
        {
            if (!BeginAction(ActiveAction.EnjoyView, "Enjoy View"))
            {
                return;
            }

            StartScenario(_selectedPed, "WORLD_HUMAN_BINOCULARS");
            Reply("I will observe the view until X is pressed.");
        }

        private void Dance()
        {
            if (!BeginAction(ActiveAction.Dance, "Dance"))
            {
                return;
            }

            if (!PlayDanceAnimation(_selectedPed))
            {
                GTA.UI.Screen.ShowSubtitle(
                    "Dance animation failed. See NPCInteractionMod.log.",
                    2500);
                StopCurrentAction(true, false);
                return;
            }

            Reply("Dance started. It will not be restarted until X.");
        }


        private void EatFood()
        {
            if (!BeginAction(ActiveAction.Eat, "Eat Food"))
            {
                return;
            }

            if (!CreateHeldFoodProp())
            {
                GTA.UI.Screen.ShowSubtitle("Food prop could not be created.", 2200);
                StopCurrentAction(true, false);
                return;
            }

            _nextEatReplayAt = 0;
            MaintainEating();
            Reply("Eating started. Press X to stop and remove the food.");
        }


        private void Exercise()
        {
            if (!BeginAction(ActiveAction.Exercise, "Exercise"))
            {
                return;
            }

            StartScenario(_selectedPed, "WORLD_HUMAN_PUSH_UPS");
            Reply("Exercise started. Press X to stop.");
        }

        // ---------------- Together ----------------

        private void RestSideBySide()
        {
            if (!BeginAction(ActiveAction.RestTogether, "Rest Side-by-Side", true))
            {
                return;
            }

            Ped player = Game.Player.Character;
            Vector3 npcPos = player.GetOffsetPosition(new Vector3(0.85f, 0.0f, 0.0f));
            SetEntityPosition(_selectedPed, npcPos, player.Heading);

            StartScenario(player, "WORLD_HUMAN_SUNBATHE_BACK");
            StartScenario(_selectedPed, "WORLD_HUMAN_SUNBATHE_BACK");
            Reply("Both characters lie down once and remain resting until X.");
        }


        private void Handshake()
        {
            if (!BeginAction(ActiveAction.Handshake, "Handshake", true))
            {
                return;
            }

            PositionPairFacingEachOther(0.85f);
            if (!PlayPairAnimation("mp_ped_interaction", "handshake_guy_a", "handshake_guy_b", 2800, false))
            {
                GTA.UI.Screen.ShowSubtitle("Handshake animation is unavailable on this game build.", 2400);
                StopCurrentAction(true, false);
                return;
            }
            _actionEndAt = Game.GameTime + 3100;
            Reply("Handshake complete.");
        }

        private void SideBySideWalk()
        {
            if (!BeginAction(ActiveAction.SideBySideWalk, "Side-by-Side Walk"))
            {
                return;
            }

            MaintainSideBySideWalk(Game.Player.Character, false);
            Reply("Start walking. The NPC will stay beside you until X.");
        }
        private void ArmInArmWalk()
        {
            if (!_enableArmInArm)
            {
                GTA.UI.Screen.ShowSubtitle("Arm-in-arm walk is disabled in NPCInteractionMod.ini.", 2300);
                return;
            }

            if (!BeginAction(ActiveAction.ArmInArmWalk, "Arm-in-Arm Walk"))
            {
                return;
            }

            MaintainSideBySideWalk(Game.Player.Character, true);
            Reply("Close side walk started. Press X to stop.");
        }


        private void DanceTogether()
        {
            if (!BeginAction(ActiveAction.DanceTogether, "Dance Together", true))
            {
                return;
            }

            PositionPairSideBySide(1.0f);

            bool playerStarted = PlayDanceAnimation(Game.Player.Character);
            bool npcStarted = PlayDanceAnimation(_selectedPed);

            if (!playerStarted || !npcStarted)
            {
                StopCurrentAction(true, false);
                return;
            }

            Reply("Both characters will dance without task restarts until X.");
        }

        private void EnjoyViewTogether()
        {
            if (!BeginAction(ActiveAction.ViewTogether, "Enjoy View Together", true))
            {
                return;
            }

            PositionPairSideBySide(0.9f);
            StartScenario(Game.Player.Character, "WORLD_HUMAN_BINOCULARS");
            StartScenario(_selectedPed, "WORLD_HUMAN_BINOCULARS");
            Reply("Both characters will observe the view until X.");
        }

        // ---------------- Reactions ----------------

        private void Wave()
        {
            if (!BeginAction(ActiveAction.Wave, "Wave"))
            {
                return;
            }

            FaceEntities(Game.Player.Character, _selectedPed, 600);

            if (!PlayAnimation(
                _selectedPed,
                "friends@frj@ig_1",
                "wave_a",
                2600,
                48))
            {
                StopCurrentAction(true, false);
                return;
            }

            _actionEndAt = Game.GameTime + 2850;
            Reply("Hello!");
        }

        private void Cheer()
        {
            if (!BeginAction(ActiveAction.Cheer, "Cheer / Clap"))
            {
                return;
            }

            StartScenario(_selectedPed, "WORLD_HUMAN_CHEERING");
            Reply("The NPC will cheer and clap until X.");
        }

        private void Cower()
        {
            if (!BeginAction(ActiveAction.Cower, "Cower"))
            {
                return;
            }

            _selectedPed.BlockPermanentEvents = true;
            Function.Call(Hash.TASK_COWER, _selectedPed.Handle, -1);
            Reply("The NPC will remain frightened until X.");
        }

        private void Flex()
        {
            if (!BeginAction(ActiveAction.Flex, "Stretch / Flex"))
            {
                return;
            }

            StartScenario(_selectedPed, "WORLD_HUMAN_MUSCLE_FLEX");
            Reply("Flexing idle started. Press X to stop.");
        }

        private void TakePhoto()
        {
            if (!BeginAction(ActiveAction.TakePhoto, "Take Photos"))
            {
                return;
            }

            StartScenario(_selectedPed, "WORLD_HUMAN_PAPARAZZI");
            Reply("Photo-taking idle started. Press X to stop.");
        }

        private void ActImpatient()
        {
            if (!BeginAction(ActiveAction.Impatient, "Act Impatient"))
            {
                return;
            }

            StartScenario(_selectedPed, "WORLD_HUMAN_STAND_IMPATIENT");
            Reply("The NPC will act impatient until X.");
        }

        // ---------------- Punishments ----------------

        private void PunishmentSlaps()
        {
            if (!BeginAction(ActiveAction.PunishmentSlaps, "Alternating Slaps x5", true))
            {
                return;
            }

            Ped player = Game.Player.Character;
            PositionPairFacingEachOther(0.86f);
            Function.Call(Hash.SET_PED_CAN_RAGDOLL, _selectedPed.Handle, false);

            // Takedown slap clips contain root movement. Lock both roots and disable
            // NPC collision so the pair does not slide apart or get interrupted.
            Function.Call(Hash.FREEZE_ENTITY_POSITION, player.Handle, true);
            Function.Call(Hash.FREEZE_ENTITY_POSITION, _selectedPed.Handle, true);
            Function.Call(Hash.SET_ENTITY_COLLISION, _selectedPed.Handle, false, false);
            _playerPositionFrozen = true;
            _selectedPositionFrozen = true;
            _selectedCollisionDisabled = true;

            if (!LoadAnimationDictionary("melee@unarmed@streamed_variations"))
            {
                GTA.UI.Screen.ShowSubtitle("Slap animations are unavailable on this game build.", 2400);
                StopCurrentAction(true, false);
                return;
            }

            _punishmentStep = 0;
            _nextPunishmentStepAt = Game.GameTime;
            MaintainPunishmentSlaps();
            Reply("Five alternating slaps started. Num0 backs out of menus; X stops the action.");
        }

        private void MaintainPunishmentSlaps()
        {
            if (!IsPedUsable(_selectedPed) || Game.GameTime < _nextPunishmentStepAt)
            {
                return;
            }

            if (_punishmentStep >= 5)
            {
                if (_actionEndAt == 0)
                {
                    _actionEndAt = Game.GameTime + 500;
                }
                return;
            }

            Ped player = Game.Player.Character;
            if (!IsPedUsable(player))
            {
                return;
            }

            bool backSlap = (_punishmentStep % 2) == 1;
            string attackerAnim = backSlap
                ? "plyr_takedown_front_backslap"
                : "plyr_takedown_front_slap";
            string victimAnim = backSlap
                ? "victim_takedown_front_backslap"
                : "victim_takedown_front_slap";

            // These synced clips need close to two seconds; the old 1.25 s duration
            // could cut them before the visible slap/contact frame.
            PlayLoadedAnimation(player, "melee@unarmed@streamed_variations", attackerAnim, 1950, 0);
            PlayLoadedAnimation(_selectedPed, "melee@unarmed@streamed_variations", victimAnim, 1950, 0);

            _punishmentStep++;
            _nextPunishmentStepAt = Game.GameTime + 2050;
        }

        private void PunishmentEarSquats()
        {
            if (!BeginAction(ActiveAction.PunishmentEarSquats, "Squat Reps x5"))
            {
                return;
            }

            Function.Call(Hash.SET_PED_CAN_RAGDOLL, _selectedPed.Handle, false);
            FaceEntities(Game.Player.Character, _selectedPed, 500);
            _punishmentStep = 0;
            _punishmentDownPhase = false;
            _nextPunishmentStepAt = Game.GameTime;
            MaintainPunishmentEarSquats();
            Reply("Five crouch/stand reps started. Exact ear-hold squats require a custom animation pack, so this stays dependency-free.");
        }

        private void MaintainPunishmentEarSquats()
        {
            if (!IsPedUsable(_selectedPed) || Game.GameTime < _nextPunishmentStepAt)
            {
                return;
            }

            if (_punishmentStep >= 5 && !_punishmentDownPhase)
            {
                if (_actionEndAt == 0)
                {
                    _actionEndAt = Game.GameTime + 650;
                }
                return;
            }

            if (!_punishmentDownPhase)
            {
                Function.Call(Hash.CLEAR_PED_TASKS, _selectedPed.Handle);
                Function.Call(Hash.TASK_COWER, _selectedPed.Handle, -1);
                _punishmentDownPhase = true;
                _nextPunishmentStepAt = Game.GameTime + 900;
            }
            else
            {
                Function.Call(Hash.CLEAR_PED_TASKS, _selectedPed.Handle);
                Function.Call(Hash.TASK_STAND_STILL, _selectedPed.Handle, 550);
                _punishmentDownPhase = false;
                _punishmentStep++;
                _nextPunishmentStepAt = Game.GameTime + 600;
            }
        }

        private void PunishmentPushUps()
        {
            if (!BeginAction(ActiveAction.PunishmentPushUps, "Push-Ups (10 sec)"))
            {
                return;
            }

            bool started = PlayAnimation(
                _selectedPed,
                "amb@world_human_push_ups@male@base",
                "base",
                -1,
                1);

            if (!started)
            {
                StartScenario(_selectedPed, "WORLD_HUMAN_PUSH_UPS");
            }

            _punishmentStartupCheckAt = Game.GameTime + 1200;
            _actionEndAt = Game.GameTime + 10000;
            Reply("Push-ups started for ten seconds.");
        }

        private void PunishmentSitUps()
        {
            if (!BeginAction(ActiveAction.PunishmentSitUps, "Sit-Ups (10 sec)"))
            {
                return;
            }

            bool started = PlayAnimation(
                _selectedPed,
                "amb@world_human_sit_ups@male@base",
                "base",
                -1,
                1);

            if (!started)
            {
                StartScenario(_selectedPed, "WORLD_HUMAN_SIT_UPS");
            }

            _punishmentStartupCheckAt = Game.GameTime + 1200;
            _actionEndAt = Game.GameTime + 10000;
            Reply("Sit-ups started for ten seconds.");
        }

        private void PunishmentRunInPlace()
        {
            if (!BeginAction(ActiveAction.PunishmentRunInPlace, "Run in Place (10 sec)"))
            {
                return;
            }

            StartScenario(_selectedPed, "WORLD_HUMAN_JOG_STANDING");
            _punishmentStartupCheckAt = Game.GameTime + 1200;
            _actionEndAt = Game.GameTime + 10000;
            Reply("Run-in-place punishment started for ten seconds.");
        }

        private void PunishmentHandsUp()
        {
            if (!BeginAction(ActiveAction.PunishmentHandsUp, "Hands-Up Timeout (10 sec)"))
            {
                return;
            }

            Ped player = Game.Player.Character;
            Function.Call(
                Hash.TASK_HANDS_UP,
                _selectedPed.Handle,
                10000,
                IsPedUsable(player) ? player.Handle : 0,
                -1,
                true);

            _actionEndAt = Game.GameTime + 10000;
            Reply("Hands-up timeout started.");
        }

        private void PunishmentDance()
        {
            if (!BeginAction(ActiveAction.PunishmentDance, "Embarrassing Dance (10 sec)"))
            {
                return;
            }

            if (!PlayDanceAnimation(_selectedPed))
            {
                StartScenario(_selectedPed, "WORLD_HUMAN_PARTYING");
            }

            _punishmentStartupCheckAt = Game.GameTime + 1200;
            _actionEndAt = Game.GameTime + 10000;
            Reply("Embarrassing dance punishment started for ten seconds.");
        }

        private void MaintainPunishmentFallback()
        {
            if (!IsPedUsable(_selectedPed) ||
                _punishmentFallbackAttempted ||
                _punishmentStartupCheckAt <= 0 ||
                Game.GameTime < _punishmentStartupCheckAt)
            {
                return;
            }

            _punishmentFallbackAttempted = true;
            bool activeScenario = Function.Call<bool>(
                Hash.IS_PED_ACTIVE_IN_SCENARIO,
                _selectedPed.Handle);

            bool activeAnimation = false;
            switch (_activeAction)
            {
                case ActiveAction.PunishmentPushUps:
                    activeAnimation = Function.Call<bool>(
                        Hash.IS_ENTITY_PLAYING_ANIM,
                        _selectedPed.Handle,
                        "amb@world_human_push_ups@male@base",
                        "base",
                        3);
                    if (!activeAnimation && !activeScenario)
                    {
                        StartScenario(_selectedPed, "WORLD_HUMAN_PUSH_UPS");
                        GTA.UI.Screen.ShowSubtitle("Push-up animation fallback activated.", 1400);
                    }
                    break;

                case ActiveAction.PunishmentSitUps:
                    activeAnimation = Function.Call<bool>(
                        Hash.IS_ENTITY_PLAYING_ANIM,
                        _selectedPed.Handle,
                        "amb@world_human_sit_ups@male@base",
                        "base",
                        3);
                    if (!activeAnimation && !activeScenario)
                    {
                        StartScenario(_selectedPed, "WORLD_HUMAN_SIT_UPS");
                        GTA.UI.Screen.ShowSubtitle("Sit-up animation fallback activated.", 1400);
                    }
                    break;

                case ActiveAction.PunishmentRunInPlace:
                    if (!activeScenario)
                    {
                        StartScenario(_selectedPed, "WORLD_HUMAN_JOG_STANDING");
                        GTA.UI.Screen.ShowSubtitle("Run-in-place task retried.", 1400);
                    }
                    break;

                case ActiveAction.PunishmentDance:
                    activeAnimation = IsDanceAnimationPlaying(_selectedPed);
                    if (!activeAnimation && !activeScenario)
                    {
                        StartScenario(_selectedPed, "WORLD_HUMAN_PARTYING");
                        GTA.UI.Screen.ShowSubtitle("Dance fallback activated.", 1400);
                    }
                    break;
            }
        }

        private static bool IsDanceAnimationPlaying(Ped ped)
        {
            if (!IsPedUsable(ped))
            {
                return false;
            }

            string maleDictionary = "anim@amb@nightclub@mini@dance@dance_solo@male@var_b@";
            string femaleDictionary = "anim@amb@nightclub@mini@dance@dance_solo@female@var_b@";

            return Function.Call<bool>(Hash.IS_ENTITY_PLAYING_ANIM, ped.Handle, maleDictionary, "high_center", 3) ||
                   Function.Call<bool>(Hash.IS_ENTITY_PLAYING_ANIM, ped.Handle, femaleDictionary, "high_center", 3);
        }

        // ---------------- Animation, scenario and prop helpers ----------------

        private void HandleTimedActionCompletion()
        {
            if (_actionEndAt <= 0 || Game.GameTime < _actionEndAt)
            {
                return;
            }

            string completed = _activeActionName;
            StopCurrentAction(true, false);
            GTA.UI.Screen.ShowSubtitle(completed + " completed.", 1500);
        }

        private void MaintainDistraction()
        {
            if (!IsPedUsable(_selectedPed))
            {
                return;
            }

            if (Game.GameTime < _nextDistractionSpeechAt)
            {
                return;
            }

            _nextDistractionSpeechAt = Game.GameTime + _random.Next(3500, 5600);
            Function.Call(
                Hash.PLAY_PED_AMBIENT_SPEECH_NATIVE,
                _selectedPed.Handle,
                "GENERIC_SHOCKED_HIGH",
                "SPEECH_PARAMS_FORCE_SHOUTED");

            foreach (Ped ped in World.GetNearbyPeds(_selectedPed.Position, 14.0f))
            {
                if (!IsPedUsable(ped) ||
                    ped.IsDead ||
                    ped.Handle == _selectedPed.Handle ||
                    ped.Handle == Game.Player.Character.Handle)
                {
                    continue;
                }

                Function.Call(
                    Hash.TASK_TURN_PED_TO_FACE_ENTITY,
                    ped.Handle,
                    _selectedPed.Handle,
                    1800);

                Function.Call(
                    Hash.TASK_LOOK_AT_ENTITY,
                    ped.Handle,
                    _selectedPed.Handle,
                    2600,
                    2048,
                    3);
            }
        }

        private bool CreateHeldFoodProp()
        {
            if (!IsPedUsable(_selectedPed))
            {
                return false;
            }

            Model model = new Model("prop_cs_burger_01");
            model.Request(1000);

            int timeout = Game.GameTime + 2500;
            while (!model.IsLoaded && Game.GameTime < timeout)
            {
                Script.Yield();
            }

            if (!model.IsLoaded || !model.IsValid || !model.IsInCdImage)
            {
                Log("Food prop model failed to load: prop_cs_burger_01");
                model.MarkAsNoLongerNeeded();
                return false;
            }

            Prop food = World.CreateProp(model, _selectedPed.Position, false, false);
            model.MarkAsNoLongerNeeded();

            if (!IsEntityUsable(food))
            {
                return false;
            }

            food.IsPersistent = true;
            _spawnedProps.Add(food);

            int handBone = Function.Call<int>(
                Hash.GET_PED_BONE_INDEX,
                _selectedPed.Handle,
                18905);

            if (handBone < 0)
            {
                Log("Food prop could not find the selected NPC hand bone.");
                food.Delete();
                _spawnedProps.Remove(food);
                return false;
            }

            AttachEntity(
                food,
                _selectedPed,
                handBone,
                new Vector3(0.13f, 0.06f, 0.02f),
                new Vector3(-130.0f, -7.0f, 0.0f));

            return true;
        }
        private void MaintainEating()
        {
            if (!IsPedUsable(_selectedPed) || Game.GameTime < _nextEatReplayAt)
            {
                return;
            }

            bool playing = Function.Call<bool>(
                Hash.IS_ENTITY_PLAYING_ANIM,
                _selectedPed.Handle,
                "mp_player_inteat@burger",
                "mp_player_int_eat_burger",
                3);

            if (playing)
            {
                return;
            }

            bool started = PlayAnimation(
                _selectedPed,
                "mp_player_inteat@burger",
                "mp_player_int_eat_burger",
                3000,
                48);

            if (!started)
            {
                GTA.UI.Screen.ShowSubtitle(
                    "Eating animation failed to load. See NPCInteractionMod.log.",
                    2500);
                StopCurrentAction(true, false);
                return;
            }

            _nextEatReplayAt = Game.GameTime + 3800;
        }


        private Ped FindNearestCombatTarget(
            Vector3 center,
            float radius,
            Ped excludedPed)
        {
            Ped player = Game.Player.Character;
            Ped nearest = null;
            float bestDistanceSquared = radius * radius;

            foreach (Ped ped in World.GetNearbyPeds(center, radius))
            {
                if (!IsPedUsable(ped) ||
                    ped.IsDead ||
                    !ped.IsHuman ||
                    ped.IsInVehicle() ||
                    ped.Handle == player.Handle ||
                    (IsPedUsable(excludedPed) && ped.Handle == excludedPed.Handle))
                {
                    continue;
                }

                if (Function.Call<bool>(
                    Hash.IS_ENTITY_A_MISSION_ENTITY,
                    ped.Handle))
                {
                    continue;
                }

                float distanceSquared = ped.Position.DistanceToSquared(center);
                if (distanceSquared < bestDistanceSquared)
                {
                    nearest = ped;
                    bestDistanceSquared = distanceSquared;
                }
            }

            return nearest;
        }

        private Ped FindThreatToPlayer(Ped player, float radius)
        {
            if (!IsPedUsable(player))
            {
                return null;
            }

            foreach (Ped ped in World.GetNearbyPeds(player.Position, radius))
            {
                if (!IsPedUsable(ped) ||
                    ped.IsDead ||
                    !ped.IsHuman ||
                    ped.Handle == player.Handle ||
                    (IsPedUsable(_selectedPed) && ped.Handle == _selectedPed.Handle))
                {
                    continue;
                }

                bool fightingPlayer = Function.Call<bool>(
                    Hash.IS_PED_IN_COMBAT,
                    ped.Handle,
                    player.Handle);

                bool damagedPlayer = Function.Call<bool>(
                    Hash.HAS_ENTITY_BEEN_DAMAGED_BY_ENTITY,
                    player.Handle,
                    ped.Handle,
                    true);

                if (fightingPlayer || damagedPlayer)
                {
                    return ped;
                }
            }

            return null;
        }

        private void IssueFollowTask(Ped target, float xOffset, float yOffset)
        {
            if (!IsPedUsable(_selectedPed) || !IsPedUsable(target))
            {
                return;
            }

            _nextMovementRefreshAt = Game.GameTime + MovementRefreshIntervalMs;
            Function.Call(
                Hash.TASK_FOLLOW_TO_OFFSET_OF_ENTITY,
                _selectedPed.Handle,
                target.Handle,
                xOffset,
                yOffset,
                0.0f,
                1.5f,
                -1,
                1.2f,
                true);
        }

        private bool PlayDanceAnimation(Ped ped)
        {
            if (!IsPedUsable(ped))
            {
                return false;
            }

            bool male = Function.Call<bool>(Hash.IS_PED_MALE, ped.Handle);
            string dictionary = male
                ? "anim@amb@nightclub@mini@dance@dance_solo@male@var_b@"
                : "anim@amb@nightclub@mini@dance@dance_solo@female@var_b@";

            return PlayAnimation(
                ped,
                dictionary,
                "high_center",
                -1,
                1);
        }


        private void StopKnownAnimations(ActiveAction previous)
        {
            Ped player = Game.Player.Character;

            if (IsPedUsable(player))
            {
                Function.Call(
                    Hash.STOP_ANIM_TASK,
                    player.Handle,
                    "anim@arena@celeb@flat@paired@no_props@",
                    "piggyback_c_player_a",
                    2.0f);

                Function.Call(
                    Hash.STOP_ANIM_TASK,
                    player.Handle,
                    "missfinale_c2mcs_1",
                    "fin_c2_mcs_1_camman",
                    2.0f);

            }

            if (IsPedUsable(_selectedPed))
            {
                Function.Call(
                    Hash.STOP_ANIM_TASK,
                    _selectedPed.Handle,
                    "anim@arena@celeb@flat@paired@no_props@",
                    "piggyback_c_player_b",
                    2.0f);

                Function.Call(
                    Hash.STOP_ANIM_TASK,
                    _selectedPed.Handle,
                    "random@mugging3",
                    "handsup_standing_base",
                    2.0f);

                Function.Call(
                    Hash.STOP_ANIM_TASK,
                    _selectedPed.Handle,
                    "random@arrests",
                    "kneeling_arrest_idle",
                    2.0f);

            }
        }

        private static Vector3 OffsetPositionByHeading(
            Vector3 origin,
            float heading,
            float right,
            float forward,
            float up)
        {
            double radians = heading * Math.PI / 180.0;
            float sin = (float)Math.Sin(radians);
            float cos = (float)Math.Cos(radians);

            return new Vector3(
                origin.X + right * cos - forward * sin,
                origin.Y + right * sin + forward * cos,
                origin.Z + up);
        }



        private static void AttachEntity(
            Entity child,
            Entity parent,
            int boneIndex,
            Vector3 position,
            Vector3 rotation)
        {
            if (child == null || parent == null ||
                !child.Exists() || !parent.Exists())
            {
                return;
            }

            // Use the native directly because some SHVDN3 package builds do not
            // expose the four-argument Entity.AttachTo overload at compile time.
            Function.Call(
                Hash.ATTACH_ENTITY_TO_ENTITY,
                child.Handle,
                parent.Handle,
                boneIndex,
                position.X,
                position.Y,
                position.Z,
                rotation.X,
                rotation.Y,
                rotation.Z,
                false,
                false,
                false,
                false,
                2,
                true);
        }
        private void StartScenario(Ped ped, string scenario)
        {
            if (!IsPedUsable(ped))
            {
                return;
            }

            Function.Call(Hash.CLEAR_PED_TASKS, ped.Handle);
            Function.Call(Hash.TASK_START_SCENARIO_IN_PLACE, ped.Handle, scenario, -1, true);
        }


        private void StartScenarioAtPosition(Ped ped, string scenario, Vector3 position, float heading)
        {
            if (!IsPedUsable(ped))
            {
                return;
            }

            Function.Call(Hash.CLEAR_PED_TASKS, ped.Handle);
            Function.Call(
                Hash.TASK_START_SCENARIO_AT_POSITION,
                ped.Handle,
                scenario,
                position.X,
                position.Y,
                position.Z,
                heading,
                -1,
                true,
                true);
        }



        private bool LoadAnimationDictionary(string dictionary)
        {
            Function.Call(Hash.REQUEST_ANIM_DICT, dictionary);

            int timeout = Game.GameTime + 3000;
            while (!Function.Call<bool>(Hash.HAS_ANIM_DICT_LOADED, dictionary))
            {
                if (Game.GameTime >= timeout)
                {
                    Log("Animation dictionary timed out: " + dictionary);
                    return false;
                }

                Script.Yield();
            }

            return true;
        }
        private bool PlayAnimation(
            Ped ped,
            string dictionary,
            string animation,
            int duration,
            int flags)
        {
            if (!IsPedUsable(ped))
            {
                return false;
            }

            if (!LoadAnimationDictionary(dictionary))
            {
                Log(
                    "Animation dictionary failed to load: " +
                    dictionary +
                    " / " +
                    animation);
                return false;
            }

            PlayLoadedAnimation(ped, dictionary, animation, duration, flags);
            return true;
        }


        private static void PlayLoadedAnimation(
            Ped ped,
            string dictionary,
            string animation,
            int duration,
            int flags)
        {
            if (!IsPedUsable(ped))
            {
                return;
            }

            Function.Call(
                Hash.TASK_PLAY_ANIM,
                ped.Handle,
                dictionary,
                animation,
                8.0f,
                -8.0f,
                duration,
                flags,
                0.0f,
                false,
                false,
                false);
        }

        private bool PlayPairAnimation(
            string dictionary,
            string playerAnimation,
            string npcAnimation,
            int duration,
            bool loop)
        {
            Ped player = Game.Player.Character;
            if (!IsPedUsable(player) || !IsPedUsable(_selectedPed))
            {
                return false;
            }

            if (!LoadAnimationDictionary(dictionary))
            {
                Log("Paired animation dictionary failed to load: " + dictionary);
                return false;
            }

            int flags = loop ? 1 : 0;
            int actualDuration = loop ? -1 : duration;

            PlayLoadedAnimation(player, dictionary, playerAnimation, actualDuration, flags);
            PlayLoadedAnimation(_selectedPed, dictionary, npcAnimation, actualDuration, flags);
            return true;
        }



        private void PositionPairFacingEachOther(float distance)
        {
            Ped player = Game.Player.Character;
            if (!IsPedUsable(player) || !IsPedUsable(_selectedPed))
            {
                return;
            }

            Function.Call(Hash.CLEAR_PED_TASKS, player.Handle);
            Function.Call(Hash.CLEAR_PED_TASKS, _selectedPed.Handle);

            Vector3 npcPosition = player.GetOffsetPosition(new Vector3(0.0f, distance, 0.0f));
            SetEntityPosition(_selectedPed, npcPosition, player.Heading + 180.0f);
            SetEntityPosition(player, player.Position, player.Heading);
        }

        private void PositionPairSideBySide(float sideOffset)
        {
            Ped player = Game.Player.Character;
            if (!IsPedUsable(player) || !IsPedUsable(_selectedPed))
            {
                return;
            }

            Vector3 npcPosition = player.GetOffsetPosition(new Vector3(sideOffset, 0.0f, 0.0f));
            SetEntityPosition(_selectedPed, npcPosition, player.Heading);
        }


        private static void SetEntityPosition(Entity entity, Vector3 position, float heading)
        {
            if (!IsEntityUsable(entity))
            {
                return;
            }

            Function.Call(
                Hash.SET_ENTITY_COORDS_NO_OFFSET,
                entity.Handle,
                position.X,
                position.Y,
                position.Z,
                false,
                false,
                false);

            Function.Call(Hash.SET_ENTITY_HEADING, entity.Handle, heading);
        }

        private static void FaceEntities(Ped player, Ped npc, int duration)
        {
            if (!IsPedUsable(player) || !IsPedUsable(npc))
            {
                return;
            }

            Function.Call(Hash.TASK_TURN_PED_TO_FACE_ENTITY, npc.Handle, player.Handle, duration);
        }

        private void Reply(string message)
        {
            GTA.UI.Screen.ShowSubtitle("NPC: " + message, 3200);
        }

        private static void Log(string message)
        {
            try
            {
                System.IO.File.AppendAllText(
                    @"scripts\NPCInteractionMod.log",
                    DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + " " + message + Environment.NewLine);
            }
            catch
            {
                // Logging must never break the mod.
            }
        }
    }
}
