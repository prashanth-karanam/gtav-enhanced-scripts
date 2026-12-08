using System;
using System.Collections.Generic;
using System.IO;
using System.Windows.Forms;
using GTA;
using GTA.Math;
using GTA.Native;
using NativeUI;

namespace BodyguardEnhanced
{
    public class Class1 : Script
    {
        private enum RulesOfEngagement
        {
            Defensive = 0,
            Offensive = 1,
            Passive = 2,
            MeleeOnly = 3
        }

        private enum AirArrivalMode
        {
            EscortAndCover = 0,
            LandAndDeliver = 1
        }

        private class BodyguardConfig
        {
            public string Name { get; set; }
            public int PedModel { get; set; }
            public int[] ModelVariants { get; set; }
            public int PrimaryWeapon { get; set; }
            public int SecondaryWeapon { get; set; }
            public int Health { get; set; }
            public int Price { get; set; }
        }

        private class VehicleConfig
        {
            public string Name { get; set; }
            public int Model { get; set; }
            public int Price { get; set; }
            public bool IsAir { get; set; }
        }

        private class ActiveBodyguard
        {
            public Ped Ped { get; set; }
            public Blip Blip { get; set; }
            public int PrimaryWeapon { get; set; }
            public int SecondaryWeapon { get; set; }
            public DateTime NextIdleAnimTime { get; set; }
            public DateTime IdleAnimEndTime { get; set; }
            public int AssignedVehicleHandle { get; set; }
            public int LastTaskRefreshMs { get; set; }
        }

        private class ActiveVehicle
        {
            public Vehicle Vehicle { get; set; }
            public Blip Blip { get; set; }
            public string Name { get; set; }
        }

        private class IncomingGroundDelivery
        {
            public Vehicle Vehicle { get; set; }
            public Ped Driver { get; set; }
            public Blip Blip { get; set; }
            public string Name { get; set; }
            public Vector3 LastTargetPos { get; set; }
            public int SpawnedAtMs { get; set; }
            public int LastRetaskMs { get; set; }
            public int StuckSinceMs { get; set; }
            public bool Arrived { get; set; }
            public int ArrivedAtMs { get; set; }
        }

        private class ActiveAirSupport
        {
            public Vehicle Vehicle { get; set; }
            public Ped Pilot { get; set; }
            public Blip Blip { get; set; }
            public string Name { get; set; }
            public bool IsJet { get; set; }
            public bool WantsLanding { get; set; }
            public bool LandingOrdered { get; set; }
            public bool LandedAndHandedOver { get; set; }
            public Vector3 LandingSpot { get; set; }
            public int LastOrderMs { get; set; }
            public int LastTargetHandle { get; set; }
            public int SpawnedAtMs { get; set; }
        }

        private enum DrivePhase
        {
            Boarding = 0,
            WaitingToDepart = 1,
            Driving = 2
        }

        private class DriveToWaypointSession
        {
            public Ped Driver { get; set; }
            public Vehicle SessionVehicle { get; set; }
            public Vector3 Destination { get; set; }
            public DrivePhase CurrentPhase { get; set; }
            public DateTime BoardingDeadline { get; set; }
            public DateTime DepartDeadline { get; set; }
            public DateTime DriveTaskNextApply { get; set; }
            public bool Hurrying { get; set; }
            public bool DriverStopped { get; set; }
            public int DrivingTicks { get; set; }
        }

        private enum MedicalCarePhase
        {
            Approaching = 0,
            Parked = 1
        }

        private class MedicalCareSession
        {
            public Ped Medic { get; set; }
            public Vehicle Vehicle { get; set; }
            public Blip Blip { get; set; }
            public MedicalCarePhase Phase { get; set; }
            public int SlowTicks { get; set; }
            public DateTime NextDriveApply { get; set; }
        }

        private static readonly Tuple<string, string>[] BodyguardIdleAnims = new[]
        {
            Tuple.Create("amb@world_human_car_park_attendant@male@idle_a", "idle_a"),
            Tuple.Create("amb@code_human_police_investigate@idle_a", "idle_a"),
            Tuple.Create("amb@world_human_guard_stand@male@idle_a", "idle_a"),
            Tuple.Create("amb@world_human_stand_impatient@male@base@idle_a", "idle_a"),
            Tuple.Create("amb@world_human_clipboard@male@idle_a", "idle_a"),
            Tuple.Create("amb@code_human_police_investigate@idle_b", "idle_b"),
            Tuple.Create("amb@world_human_leaning@male@wall@back@right_leg_up@idle_a", "idle_a")
        };

        private readonly MenuPool pool = new MenuPool();
        private UIMenu mainMenu;
        private UIMenu recruitmentMenu;
        private UIMenu fleetMenu;
        private UIMenu tacticalMenu;
        private UIMenu vipMenu;
        private UIMenu customBodyguardsMenu;
        private UIMenu fleetStandardMenu;
        private UIMenu fleetArmoredMenu;
        private UIMenu fleetAirMenu;
        private UIMenu fleetCustomVehiclesMenu;
        private UIMenu guardManagementMenu;

        private UIMenuItem streetMuscleItem;
        private UIMenuItem professionalSecurityItem;
        private UIMenuItem privateContractorItem;
        private UIMenuItem tacticalResponseItem;
        private UIMenuItem usMilitaryItem;
        private readonly List<UIMenuItem> customBodyguardItems = new List<UIMenuItem>();
        private readonly List<UIMenuItem> standardVehicleItems = new List<UIMenuItem>();
        private readonly List<UIMenuItem> armoredVehicleItems = new List<UIMenuItem>();
        private readonly List<UIMenuItem> airVehicleItems = new List<UIMenuItem>();
        private readonly List<UIMenuItem> customVehicleItems = new List<UIMenuItem>();

        private UIMenuListItem airArrivalModeItem;
        private UIMenuItem dismissAirSupportItem;

        private UIMenuItem dismissAllGuardsItem;
        private UIMenuListItem rulesOfEngagementItem;
        private UIMenuItem holdPositionItem;
        private UIMenuItem cancelAllTasksItem;
        private UIMenuItem driveToWaypointItem;
        private UIMenuListItem driverModeItem;
        private UIMenuItem convoyModeItem;

        private UIMenuItem bribeAuthoritiesItem;
        private UIMenuItem politicalImmunityItem;
        private UIMenuItem medicalCareItem;

        private ScriptSettings config;
        private Keys menuKey = Keys.F7;
        private Keys assassinKey = Keys.C;
        private Keys boardKey = Keys.F;
        private Keys healKey = Keys.E;

        private BodyguardConfig streetMuscleConfig;
        private BodyguardConfig professionalSecurityConfig;
        private BodyguardConfig privateContractorConfig;
        private BodyguardConfig tacticalResponseConfig;
        private BodyguardConfig usMilitaryConfig;
        private readonly List<BodyguardConfig> customBodyguardConfigs = new List<BodyguardConfig>();
        private readonly List<VehicleConfig> standardVehicleConfigs = new List<VehicleConfig>();
        private readonly List<VehicleConfig> armoredVehicleConfigs = new List<VehicleConfig>();
        private readonly List<VehicleConfig> airVehicleConfigs = new List<VehicleConfig>();
        private readonly List<VehicleConfig> customVehicleConfigs = new List<VehicleConfig>();

        private readonly List<ActiveBodyguard> activeBodyguards = new List<ActiveBodyguard>();
        private readonly List<ActiveVehicle> activeVehicles = new List<ActiveVehicle>();
        private readonly List<IncomingGroundDelivery> groundDeliveries = new List<IncomingGroundDelivery>();
        private readonly List<ActiveAirSupport> activeAirUnits = new List<ActiveAirSupport>();

        private RulesOfEngagement currentROE = RulesOfEngagement.Defensive;
        private AirArrivalMode currentAirMode = AirArrivalMode.EscortAndCover;
        private bool holdPositionActive = false;
        private bool convoyActive = false;
        private bool immunityActive = false;
        private DateTime immunityEndTime = DateTime.MinValue;

        private DriveToWaypointSession driveSession = null;
        private MedicalCareSession medicalCareSession = null;

        private int medicalBaseCost = 2500;
        private int medicalPercentCost = 25;

        private bool menuKeyWasPressed = false;
        private bool assassinKeyWasPressed = false;
        private bool healKeyWasPressed = false;
        private int holdEnterTicks = 0;

        private int lastConvoyProcessMs = 0;
        private int lastCombatScanMs = 0;
        private int lastDeliveryProcessMs = 0;
        private int lastAirProcessMs = 0;
        private int lastStatusCheckMs = 0;
        private DateTime playerIdleStart = DateTime.MaxValue;

        private RelationshipGroup guardRelGroup;
        private bool guardRelGroupInitialized = false;
        private readonly Random rng = new Random();

        public Class1()
        {
            try
            {
                LoadConfiguration();
                InitializeMenus();
                AttachEventHandlers();
                Tick += OnTick;
                Aborted += OnAborted;
                Interval = 0;
                Notify("~g~Bodyguard Enhanced loaded! Press " + menuKey.ToString() + " or RB + DPad Down.");
            }
            catch (Exception ex)
            {
                Notify("~r~Bodyguard Enhanced failed to load: " + ex.Message);
            }
        }

        private void Notify(string message)
        {
            try
            {
                GTA.UI.Notification.PostTicker(message, true, false);
            }
            catch
            {
                try { GTA.UI.Screen.ShowSubtitle(message, 3500); } catch { }
            }
        }

        private static int ParseHash(string hexOrDec, int fallback)
        {
            if (string.IsNullOrEmpty(hexOrDec)) return fallback;
            string s = hexOrDec.Trim();
            try
            {
                if (s.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
                {
                    uint u = Convert.ToUInt32(s.Substring(2), 16);
                    return unchecked((int)u);
                }
                int val;
                if (int.TryParse(s, out val)) return val;
                return Function.Call<int>(Hash.GET_HASH_KEY, s);
            }
            catch
            {
                return fallback;
            }
        }

        private void EnsureGuardRelationshipGroup(Ped player)
        {
            try
            {
                if (!guardRelGroupInitialized)
                {
                    guardRelGroup = World.AddRelationshipGroup("BODYGUARD_ENHANCED_GUARDS");
                    guardRelGroupInitialized = true;
                }
                if (player != null && player.Exists())
                {
                    RelationshipGroup playerGrp = player.RelationshipGroup;
                    guardRelGroup.SetRelationshipBetweenGroups(playerGrp, Relationship.Companion, true);
                }
            }
            catch
            {
            }
        }

        private void LoadConfiguration()
        {
            try
            {
                config = ScriptSettings.Load("scripts\\BodyguardMod.ini");
                string mKey = config.GetValue("Settings", "MenuKey", "F7");
                string aKey = config.GetValue("Settings", "AssassinKey", "C");
                string bKey = config.GetValue("Settings", "BoardKey", "F");
                string hKey = config.GetValue("Settings", "HealKey", "E");

                Keys parsed;
                if (Enum.TryParse(mKey, true, out parsed)) menuKey = parsed;
                if (Enum.TryParse(aKey, true, out parsed)) assassinKey = parsed;
                if (Enum.TryParse(bKey, true, out parsed)) boardKey = parsed;
                if (Enum.TryParse(hKey, true, out parsed)) healKey = parsed;

                streetMuscleConfig = new BodyguardConfig
                {
                    Name = "Street Muscle",
                    PedModel = unchecked((int)0xDB729238u),
                    ModelVariants = new[] { unchecked((int)0xDB729238u), unchecked((int)0xE83B93B7u), unchecked((int)0x84302B09u) },
                    PrimaryWeapon = unchecked((int)0x1B06D571u), // Pistol
                    SecondaryWeapon = 0,
                    Health = 150,
                    Price = config.GetValue("PresetPrices", "StreetMuscle", 250)
                };

                professionalSecurityConfig = new BodyguardConfig
                {
                    Name = "Professional Security",
                    PedModel = unchecked((int)0xF161D212u),
                    ModelVariants = null,
                    PrimaryWeapon = unchecked((int)0x2930C1ABu), // Assault SMG / Carbine
                    SecondaryWeapon = unchecked((int)0x1B06D571u),
                    Health = 200,
                    Price = config.GetValue("PresetPrices", "ProfessionalSecurity", 600)
                };

                privateContractorConfig = new BodyguardConfig
                {
                    Name = "Private Contractor",
                    PedModel = unchecked((int)0x2EFEAFD5u),
                    ModelVariants = null,
                    PrimaryWeapon = unchecked((int)0xBFEFFF6Du), // Assault Rifle
                    SecondaryWeapon = unchecked((int)0x5EF9FEC4u), // Combat Pistol
                    Health = 300,
                    Price = config.GetValue("PresetPrices", "PrivateContractor", 1200)
                };

                tacticalResponseConfig = new BodyguardConfig
                {
                    Name = "Tactical Response",
                    PedModel = unchecked((int)0x8D8F1B10u), // SWAT
                    ModelVariants = null,
                    PrimaryWeapon = unchecked((int)0x83BF0278u), // Carbine Rifle
                    SecondaryWeapon = unchecked((int)0x5EF9FEC4u),
                    Health = 400,
                    Price = config.GetValue("PresetPrices", "TacticalResponse", 2500)
                };

                usMilitaryConfig = new BodyguardConfig
                {
                    Name = "US Military",
                    PedModel = unchecked((int)0x72C0CAD2u), // Marine 03
                    ModelVariants = null,
                    PrimaryWeapon = unchecked((int)0xAF113F99u), // Special Carbine Mk2 / Adv Rifle
                    SecondaryWeapon = unchecked((int)0x5EF9FEC4u),
                    Health = 500,
                    Price = config.GetValue("PresetPrices", "USMilitary", 4000)
                };

                customBodyguardConfigs.Clear();
                for (int i = 1; i <= 50; i++)
                {
                    string sec = "CustomBodyguard" + i;
                    int pedHash = ParseHash(config.GetValue(sec, "PedHash", "0x0"), 0);
                    int pri = ParseHash(config.GetValue(sec, "PrimaryWeaponHash", "0x0"), 0);
                    int secW = ParseHash(config.GetValue(sec, "SecondaryWeaponHash", "0x0"), 0);
                    int hp = config.GetValue(sec, "Health", 200);
                    int price = config.GetValue(sec, "Price", 1000);
                    customBodyguardConfigs.Add(new BodyguardConfig
                    {
                        Name = "Custom Guard " + i,
                        PedModel = pedHash,
                        PrimaryWeapon = pri,
                        SecondaryWeapon = secW,
                        Health = hp,
                        Price = price
                    });
                }

                standardVehicleConfigs.Clear();
                standardVehicleConfigs.Add(new VehicleConfig { Name = "Granger", Model = Function.Call<int>(Hash.GET_HASH_KEY, "granger"), Price = config.GetValue("StandardVehiclePrices", "Granger", 400) });
                standardVehicleConfigs.Add(new VehicleConfig { Name = "Buffalo STX", Model = Function.Call<int>(Hash.GET_HASH_KEY, "buffalo4"), Price = config.GetValue("StandardVehiclePrices", "BuffaloSTX", 500) });
                standardVehicleConfigs.Add(new VehicleConfig { Name = "Baller", Model = unchecked((int)0x08852855u), Price = config.GetValue("StandardVehiclePrices", "Baller", 600) });
                standardVehicleConfigs.Add(new VehicleConfig { Name = "Oracle", Model = unchecked((int)0xE18195B2u), Price = config.GetValue("StandardVehiclePrices", "Oracle", 700) });
                standardVehicleConfigs.Add(new VehicleConfig { Name = "Benefactor XLS", Model = unchecked((int)0x47BBCF2Eu), Price = config.GetValue("StandardVehiclePrices", "BenefactorXLS", 700) });
                standardVehicleConfigs.Add(new VehicleConfig { Name = "Cavalcade XL", Model = Function.Call<int>(Hash.GET_HASH_KEY, "cavalcade3"), Price = config.GetValue("StandardVehiclePrices", "CavalcadeXL", 700) });
                standardVehicleConfigs.Add(new VehicleConfig { Name = "Dubsta", Model = unchecked((int)0x462FE277u), Price = config.GetValue("StandardVehiclePrices", "Dubsta", 800) });
                standardVehicleConfigs.Add(new VehicleConfig { Name = "Cognoscenti", Model = unchecked((int)0x86FE0B60u), Price = config.GetValue("StandardVehiclePrices", "Cognoscenti", 1000) });
                standardVehicleConfigs.Add(new VehicleConfig { Name = "Schafter LWB", Model = unchecked((int)0xA774B5A6u), Price = config.GetValue("StandardVehiclePrices", "SchafterLWB", 1200) });
                standardVehicleConfigs.Add(new VehicleConfig { Name = "Exemplar", Model = unchecked((int)0xFFB15B5Eu), Price = config.GetValue("StandardVehiclePrices", "Exemplar", 1200) });
                standardVehicleConfigs.Add(new VehicleConfig { Name = "Huntley S", Model = unchecked((int)0x1D06D681u), Price = config.GetValue("StandardVehiclePrices", "HuntleyS", 1500) });
                standardVehicleConfigs.Add(new VehicleConfig { Name = "Super Diamond", Model = unchecked((int)0x42F2ED16u), Price = config.GetValue("StandardVehiclePrices", "SuperDiamond", 2000) });
                standardVehicleConfigs.Add(new VehicleConfig { Name = "Toros", Model = Function.Call<int>(Hash.GET_HASH_KEY, "toros"), Price = config.GetValue("StandardVehiclePrices", "Toros", 2000) });
                standardVehicleConfigs.Add(new VehicleConfig { Name = "Dubsta 6x6", Model = Function.Call<int>(Hash.GET_HASH_KEY, "dubsta3"), Price = config.GetValue("StandardVehiclePrices", "Dubsta6x6", 2500) });
                standardVehicleConfigs.Add(new VehicleConfig { Name = "Enus Jubilee", Model = unchecked((int)0x1B8165D3u), Price = config.GetValue("StandardVehiclePrices", "Jubilee", 3000) });
                standardVehicleConfigs.Sort(delegate(VehicleConfig a, VehicleConfig b) { return a.Price.CompareTo(b.Price); });

                armoredVehicleConfigs.Clear();
                armoredVehicleConfigs.Add(new VehicleConfig { Name = "Benefactor XLS Armored", Model = unchecked((int)0xE6401328u), Price = config.GetValue("ArmoredVehiclePrices", "XLSArmored", 2000) });
                armoredVehicleConfigs.Add(new VehicleConfig { Name = "Baller LE LWB Armored", Model = unchecked((int)0x27B4E6B0u), Price = config.GetValue("ArmoredVehiclePrices", "BallerArmored", 2000) });
                armoredVehicleConfigs.Add(new VehicleConfig { Name = "Cognoscenti Armored", Model = unchecked((int)0xDBF2D57Au), Price = config.GetValue("ArmoredVehiclePrices", "CognoscentiArmored", 2500) });
                armoredVehicleConfigs.Add(new VehicleConfig { Name = "Schafter LWB Armored", Model = unchecked((int)0x72934BE4u), Price = config.GetValue("ArmoredVehiclePrices", "SchafterLWBArmored", 2500) });
                armoredVehicleConfigs.Add(new VehicleConfig { Name = "Armored Kuruma", Model = unchecked((int)0x187D938Du), Price = config.GetValue("ArmoredVehiclePrices", "KurumaArmored", 3500) });
                armoredVehicleConfigs.Add(new VehicleConfig { Name = "Insurgent", Model = unchecked((int)0x7B7E56F0u), Price = config.GetValue("ArmoredVehiclePrices", "Insurgent", 5000) });

                airVehicleConfigs.Clear();
                airVehicleConfigs.Add(new VehicleConfig { Name = "Buzzard Attack Chopper", Model = unchecked((int)0x2F03547Bu), Price = config.GetValue("AirVehiclePrices", "Buzzard", 10000), IsAir = true });
                airVehicleConfigs.Add(new VehicleConfig { Name = "Frogger", Model = unchecked((int)0x2C634FBDu), Price = config.GetValue("AirVehiclePrices", "Frogger", 13000), IsAir = true });
                airVehicleConfigs.Add(new VehicleConfig { Name = "Swift", Model = unchecked((int)0xEBC24DF2u), Price = config.GetValue("AirVehiclePrices", "Swift", 25000), IsAir = true });
                airVehicleConfigs.Add(new VehicleConfig { Name = "Super Volito Carbon", Model = unchecked((int)0x9C5E5644u), Price = config.GetValue("AirVehiclePrices", "SuperVolitoCarbon", 30000), IsAir = true });
                airVehicleConfigs.Add(new VehicleConfig { Name = "Volatus", Model = unchecked((int)0x920016F1u), Price = config.GetValue("AirVehiclePrices", "Volatus", 40000), IsAir = true });
                airVehicleConfigs.Add(new VehicleConfig { Name = "Savage Gunship", Model = Function.Call<int>(Hash.GET_HASH_KEY, "savage"), Price = config.GetValue("AirVehiclePrices", "Savage", 45000), IsAir = true });
                airVehicleConfigs.Add(new VehicleConfig { Name = "FH-1 Hunter", Model = Function.Call<int>(Hash.GET_HASH_KEY, "hunter"), Price = config.GetValue("AirVehiclePrices", "Hunter", 55000), IsAir = true });
                airVehicleConfigs.Add(new VehicleConfig { Name = "Akula Stealth Chopper", Model = Function.Call<int>(Hash.GET_HASH_KEY, "akula"), Price = config.GetValue("AirVehiclePrices", "Akula", 60000), IsAir = true });
                airVehicleConfigs.Add(new VehicleConfig { Name = "P-996 LAZER Fighter Jet", Model = Function.Call<int>(Hash.GET_HASH_KEY, "lazer"), Price = config.GetValue("AirVehiclePrices", "Lazer", 75000), IsAir = true });
                airVehicleConfigs.Add(new VehicleConfig { Name = "Hydra VTOL Jet", Model = Function.Call<int>(Hash.GET_HASH_KEY, "hydra"), Price = config.GetValue("AirVehiclePrices", "Hydra", 80000), IsAir = true });
                airVehicleConfigs.Add(new VehicleConfig { Name = "F-160 Raiju Stealth Jet", Model = Function.Call<int>(Hash.GET_HASH_KEY, "raiju"), Price = config.GetValue("AirVehiclePrices", "Raiju", 95000), IsAir = true });
                airVehicleConfigs.Add(new VehicleConfig { Name = "B-11 Strikeforce", Model = Function.Call<int>(Hash.GET_HASH_KEY, "strikeforce"), Price = config.GetValue("AirVehiclePrices", "Strikeforce", 85000), IsAir = true });

                customVehicleConfigs.Clear();
                for (int i = 1; i <= 50; i++)
                {
                    string sec = "CustomVehicle" + i;
                    int vHash = ParseHash(config.GetValue(sec, "VehicleHash", "0x0"), 0);
                    int price = config.GetValue(sec, "Price", 500);
                    customVehicleConfigs.Add(new VehicleConfig
                    {
                        Name = "Custom Vehicle " + i,
                        Model = vHash,
                        Price = price
                    });
                }

                medicalBaseCost = config.GetValue("MedicalCarePrices", "BaseCost", 2500);
                medicalPercentCost = config.GetValue("MedicalCarePrices", "CostPerHealthPercent", 25);
            }
            catch (Exception ex)
            {
                Notify("~r~Config error: " + ex.Message);
            }
        }

        private void InitializeMenus()
        {
            mainMenu = new UIMenu("Bodyguard Menu", "For all your security needs.");
            recruitmentMenu = new UIMenu("Recruitment Center", "Hire bodyguards");
            fleetMenu = new UIMenu("Fleet Management", "Dispatch vehicles & air support");
            tacticalMenu = new UIMenu("Tactical Commands", "Control squad & convoy");
            vipMenu = new UIMenu("VIP Services", "Special executive support");
            customBodyguardsMenu = new UIMenu("Custom Bodyguards", "Configured in BodyguardMod.ini");
            fleetStandardMenu = new UIMenu("Standard Transport", "Dispatched to your location");
            fleetArmoredMenu = new UIMenu("Armored Division", "Dispatched to your location");
            fleetAirMenu = new UIMenu("Air Support", "Choppers & fighter jets fly in to you");
            fleetCustomVehiclesMenu = new UIMenu("Custom Vehicles", "Configured in BodyguardMod.ini");
            guardManagementMenu = new UIMenu("Guard Management", "Monitor your active bodyguards.");

            streetMuscleItem = new UIMenuItem(streetMuscleConfig.Name, string.Format("Basic street protection. ~g~${0}", streetMuscleConfig.Price));
            professionalSecurityItem = new UIMenuItem(professionalSecurityConfig.Name, string.Format("Trained security personnel. ~g~${0}", professionalSecurityConfig.Price));
            privateContractorItem = new UIMenuItem(privateContractorConfig.Name, string.Format("Elite tactical operator. ~g~${0}", privateContractorConfig.Price));
            tacticalResponseItem = new UIMenuItem(tacticalResponseConfig.Name, string.Format("SWAT-trained specialist. ~g~${0}", tacticalResponseConfig.Price));
            usMilitaryItem = new UIMenuItem(usMilitaryConfig.Name, string.Format("Military-grade protection. ~g~${0}", usMilitaryConfig.Price));

            recruitmentMenu.AddItem(streetMuscleItem);
            recruitmentMenu.AddItem(professionalSecurityItem);
            recruitmentMenu.AddItem(privateContractorItem);
            recruitmentMenu.AddItem(tacticalResponseItem);
            recruitmentMenu.AddItem(usMilitaryItem);

            var customGuardsSubItem = new UIMenuItem("Custom Bodyguards", "Configured in BodyguardMod.ini");
            recruitmentMenu.AddItem(customGuardsSubItem);
            recruitmentMenu.BindMenuToItem(customBodyguardsMenu, customGuardsSubItem);
            for (int i = 0; i < customBodyguardConfigs.Count; i++)
            {
                BodyguardConfig cfg = customBodyguardConfigs[i];
                if (cfg.PedModel != 0)
                {
                    var item = new UIMenuItem(cfg.Name, string.Format("Custom bodyguard. ~g~${0}", cfg.Price));
                    customBodyguardItems.Add(item);
                    customBodyguardsMenu.AddItem(item);
                }
                else
                {
                    customBodyguardItems.Add(null);
                }
            }

            foreach (VehicleConfig vc in standardVehicleConfigs)
            {
                var item = new UIMenuItem(vc.Name, string.Format("Dispatched to you on road. ~g~${0}", vc.Price));
                standardVehicleItems.Add(item);
                fleetStandardMenu.AddItem(item);
            }

            foreach (VehicleConfig vc in armoredVehicleConfigs)
            {
                var item = new UIMenuItem(vc.Name, string.Format("Armored vehicle dispatched to you. ~g~${0}", vc.Price));
                armoredVehicleItems.Add(item);
                fleetArmoredMenu.AddItem(item);
            }

            var airModes = new List<object> { "Escort & Cover", "Land & Deliver" };
            airArrivalModeItem = new UIMenuListItem("Air Arrival Mode", airModes, 0,
                "Escort & Cover: choppers/fighter jets fly in & cover you. Land & Deliver: choppers land near you for pickup (jets always escort).");
            fleetAirMenu.AddItem(airArrivalModeItem);

            dismissAirSupportItem = new UIMenuItem("Dismiss Air Support", "Dismiss active escort choppers and fighter jets.");
            fleetAirMenu.AddItem(dismissAirSupportItem);

            foreach (VehicleConfig vc in airVehicleConfigs)
            {
                var item = new UIMenuItem(vc.Name, string.Format("Flies in from afar like police air support. ~g~${0}", vc.Price));
                airVehicleItems.Add(item);
                fleetAirMenu.AddItem(item);
            }

            for (int i = 0; i < customVehicleConfigs.Count; i++)
            {
                VehicleConfig vc = customVehicleConfigs[i];
                if (vc.Model != 0)
                {
                    var item = new UIMenuItem(vc.Name, string.Format("Dispatched to your location. ~g~${0}", vc.Price));
                    customVehicleItems.Add(item);
                    fleetCustomVehiclesMenu.AddItem(item);
                }
                else
                {
                    customVehicleItems.Add(null);
                }
            }

            var stdSub = new UIMenuItem("Standard Transport", "Dispatched to your location");
            fleetMenu.AddItem(stdSub);
            fleetMenu.BindMenuToItem(fleetStandardMenu, stdSub);

            var armSub = new UIMenuItem("Armored Division", "Dispatched to your location");
            fleetMenu.AddItem(armSub);
            fleetMenu.BindMenuToItem(fleetArmoredMenu, armSub);

            var airSub = new UIMenuItem("Air Support", "Choppers & fighter jets fly in to you");
            fleetMenu.AddItem(airSub);
            fleetMenu.BindMenuToItem(fleetAirMenu, airSub);

            var custVehSub = new UIMenuItem("Custom Vehicles", "Configured in BodyguardMod.ini");
            fleetMenu.AddItem(custVehSub);
            fleetMenu.BindMenuToItem(fleetCustomVehiclesMenu, custVehSub);

            var roeChoices = new List<object> { "Defensive", "Offensive", "Passive", "Melee Only" };
            rulesOfEngagementItem = new UIMenuListItem("Rules of Engagement", roeChoices, 0,
                "Scroll Left/Right or press Enter to switch between Defensive, Offensive, Passive, and Melee Only.");

            holdPositionItem = new UIMenuItem("Hold Position", "Order guards to hold their current positions. Activate again to release.");
            holdPositionItem.SetRightLabel("~r~OFF");

            cancelAllTasksItem = new UIMenuItem("Cancel All Tasks", "Clear all current tasks for every guard and reset behaviour.");

            convoyModeItem = new UIMenuItem("Convoy Mode", "Guards enter their own cars/choppers/jets and escort your vehicle.");
            convoyModeItem.SetRightLabel("~r~OFF");

            driveToWaypointItem = new UIMenuItem("Drive to Waypoint", "Assigns a guard as driver to take you to your map waypoint.");

            var driverChoices = new List<object> { "Normal", "Hurry", "Stop", "Resume" };
            driverModeItem = new UIMenuListItem("Driver Mode", driverChoices, 0, "Control the driver during an active drive session.");

            dismissAllGuardsItem = new UIMenuItem("Dismiss All Guards", "Remove all bodyguards from your service.");

            tacticalMenu.AddItem(rulesOfEngagementItem);
            tacticalMenu.AddItem(convoyModeItem);
            tacticalMenu.AddItem(holdPositionItem);
            tacticalMenu.AddItem(cancelAllTasksItem);
            tacticalMenu.AddItem(driveToWaypointItem);
            tacticalMenu.AddItem(driverModeItem);
            tacticalMenu.AddItem(dismissAllGuardsItem);

            bribeAuthoritiesItem = new UIMenuItem("Bribe Authorities", "Clear wanted level. 1-2 stars: ~g~$500~w~ | 3 stars: ~g~$2,500~w~ | 4-5 stars: ~g~$10,000");
            politicalImmunityItem = new UIMenuItem("Political Immunity", "Suppress your wanted level completely for 5 minutes. ~g~$15,000");
            medicalCareItem = new UIMenuItem("Medical Care", string.Format("A medic drives to you and heals everyone. ~g~${0}~w~ base + ~g~${1}~w~ per 1% HP.", medicalBaseCost, medicalPercentCost));

            vipMenu.AddItem(bribeAuthoritiesItem);
            vipMenu.AddItem(politicalImmunityItem);
            vipMenu.AddItem(medicalCareItem);

            var recSub = new UIMenuItem("Recruitment Center", "Hire bodyguards");
            mainMenu.AddItem(recSub);
            mainMenu.BindMenuToItem(recruitmentMenu, recSub);

            var fleetSub = new UIMenuItem("Fleet Management", "Dispatch vehicles & air support");
            mainMenu.AddItem(fleetSub);
            mainMenu.BindMenuToItem(fleetMenu, fleetSub);

            var tacSub = new UIMenuItem("Tactical Commands", "Control squad & convoy");
            mainMenu.AddItem(tacSub);
            mainMenu.BindMenuToItem(tacticalMenu, tacSub);

            var vipSub = new UIMenuItem("VIP Services", "Special executive support");
            mainMenu.AddItem(vipSub);
            mainMenu.BindMenuToItem(vipMenu, vipSub);

            var gmSub = new UIMenuItem("Guard Management", "Monitor your active bodyguards.");
            mainMenu.AddItem(gmSub);
            mainMenu.BindMenuToItem(guardManagementMenu, gmSub);

            pool.Add(mainMenu);
            pool.Add(recruitmentMenu);
            pool.Add(fleetMenu);
            pool.Add(tacticalMenu);
            pool.Add(vipMenu);
            pool.Add(customBodyguardsMenu);
            pool.Add(fleetStandardMenu);
            pool.Add(fleetArmoredMenu);
            pool.Add(fleetAirMenu);
            pool.Add(fleetCustomVehiclesMenu);
            pool.Add(guardManagementMenu);

            pool.RefreshIndex();
            pool.DisableInstructionalButtons = false;
        }

        private void AttachEventHandlers()
        {
            streetMuscleItem.Activated += delegate(UIMenu s, UIMenuItem i) { SpawnBodyguard(streetMuscleConfig); };
            professionalSecurityItem.Activated += delegate(UIMenu s, UIMenuItem i) { SpawnBodyguard(professionalSecurityConfig); };
            privateContractorItem.Activated += delegate(UIMenu s, UIMenuItem i) { SpawnBodyguard(privateContractorConfig); };
            tacticalResponseItem.Activated += delegate(UIMenu s, UIMenuItem i) { SpawnBodyguard(tacticalResponseConfig); };
            usMilitaryItem.Activated += delegate(UIMenu s, UIMenuItem i) { SpawnBodyguard(usMilitaryConfig); };

            for (int i = 0; i < customBodyguardItems.Count; i++)
            {
                if (customBodyguardItems[i] != null)
                {
                    int idx = i;
                    customBodyguardItems[i].Activated += delegate(UIMenu s, UIMenuItem it) { SpawnBodyguard(customBodyguardConfigs[idx]); };
                }
            }

            for (int i = 0; i < standardVehicleItems.Count; i++)
            {
                int idx = i;
                standardVehicleItems[i].Activated += delegate(UIMenu s, UIMenuItem it) { DispatchVehicleArrival(standardVehicleConfigs[idx]); };
            }

            for (int i = 0; i < armoredVehicleItems.Count; i++)
            {
                int idx = i;
                armoredVehicleItems[i].Activated += delegate(UIMenu s, UIMenuItem it) { DispatchVehicleArrival(armoredVehicleConfigs[idx]); };
            }

            airArrivalModeItem.OnListChanged += delegate(UIMenuListItem s, int newIdx) { ApplySelectedAirMode(); };
            airArrivalModeItem.Activated += delegate(UIMenu s, UIMenuItem i) { ApplySelectedAirMode(); };
            dismissAirSupportItem.Activated += delegate(UIMenu s, UIMenuItem i) { DismissAllAirSupport(); };

            for (int i = 0; i < airVehicleItems.Count; i++)
            {
                int idx = i;
                airVehicleItems[i].Activated += delegate(UIMenu s, UIMenuItem it) { DispatchVehicleArrival(airVehicleConfigs[idx]); };
            }

            for (int i = 0; i < customVehicleItems.Count; i++)
            {
                if (customVehicleItems[i] != null)
                {
                    int idx = i;
                    customVehicleItems[i].Activated += delegate(UIMenu s, UIMenuItem it) { DispatchVehicleArrival(customVehicleConfigs[idx]); };
                }
            }

            // Fix: apply ROE immediately BOTH on Left/Right scroll AND on Enter press!
            rulesOfEngagementItem.OnListChanged += delegate(UIMenuListItem s, int newIdx) { ApplySelectedROE(); };
            rulesOfEngagementItem.Activated += delegate(UIMenu s, UIMenuItem it) { ApplySelectedROE(); };
            tacticalMenu.OnListChange += delegate(UIMenu s, UIMenuListItem item, int newIdx)
            {
                if (item == rulesOfEngagementItem) ApplySelectedROE();
                else if (item == driverModeItem) ApplyDriverMode();
            };

            convoyModeItem.Activated += delegate(UIMenu s, UIMenuItem it) { ToggleConvoyMode(); };
            holdPositionItem.Activated += delegate(UIMenu s, UIMenuItem it) { ToggleHoldPosition(); };
            cancelAllTasksItem.Activated += delegate(UIMenu s, UIMenuItem it) { CancelAllTasks(); };
            driveToWaypointItem.Activated += delegate(UIMenu s, UIMenuItem it) { InitiateDriveToWaypoint(); };
            driverModeItem.OnListChanged += delegate(UIMenuListItem s, int newIdx) { ApplyDriverMode(); };
            driverModeItem.Activated += delegate(UIMenu s, UIMenuItem it) { ApplyDriverMode(); };
            dismissAllGuardsItem.Activated += delegate(UIMenu s, UIMenuItem it) { DismissAllGuards(); };

            guardManagementMenu.OnMenuOpen += delegate(UIMenu s) { RefreshGuardManagementMenu(); };

            bribeAuthoritiesItem.Activated += delegate(UIMenu s, UIMenuItem it) { BribeAuthorities(); };
            politicalImmunityItem.Activated += delegate(UIMenu s, UIMenuItem it) { ActivatePoliticalImmunity(); };
            medicalCareItem.Activated += delegate(UIMenu s, UIMenuItem it) { ActivateMedicalCare(); };
        }

        private void ApplySelectedAirMode()
        {
            string sel = "Escort & Cover";
            try
            {
                object obj = airArrivalModeItem.Items[airArrivalModeItem.Index];
                if (obj != null) sel = obj.ToString();
            }
            catch { }

            if (sel.IndexOf("Land", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                currentAirMode = AirArrivalMode.LandAndDeliver;
                GTA.UI.Screen.ShowSubtitle("~y~Air Arrival: ~w~Choppers fly in and land near you (Jets always escort).", 3000);
            }
            else
            {
                currentAirMode = AirArrivalMode.EscortAndCover;
                GTA.UI.Screen.ShowSubtitle("~g~Air Arrival: ~w~Choppers & fighter jets fly in and cover you.", 3000);
            }
        }

        private void ApplySelectedROE()
        {
            string sel = "Defensive";
            try
            {
                object obj = rulesOfEngagementItem.Items[rulesOfEngagementItem.Index];
                if (obj != null) sel = obj.ToString();
            }
            catch { }

            if (string.Equals(sel, "Offensive", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(sel, "Aggressive", StringComparison.OrdinalIgnoreCase))
            {
                currentROE = RulesOfEngagement.Offensive;
            }
            else if (string.Equals(sel, "Passive", StringComparison.OrdinalIgnoreCase))
            {
                currentROE = RulesOfEngagement.Passive;
            }
            else if (string.Equals(sel, "Melee Only", StringComparison.OrdinalIgnoreCase))
            {
                currentROE = RulesOfEngagement.MeleeOnly;
            }
            else
            {
                currentROE = RulesOfEngagement.Defensive;
            }

            if (activeBodyguards.Count == 0 && activeAirUnits.Count == 0)
            {
                GTA.UI.Screen.ShowSubtitle("~y~Rules of Engagement set to: ~w~" + sel + " ~y~(applies to future guards).", 3000);
                return;
            }

            foreach (ActiveBodyguard bg in activeBodyguards)
            {
                if (bg.Ped == null || !bg.Ped.Exists() || bg.Ped.IsDead) continue;
                bool isDriving = IsGuardDrivingAssignedVehicle(bg.Ped);

                if (currentROE == RulesOfEngagement.MeleeOnly)
                {
                    bg.Ped.Weapons.RemoveAll();
                    bg.Ped.Weapons.Give(WeaponHash.Unarmed, 1, true, true);
                }
                else
                {
                    if (bg.PrimaryWeapon != 0 && !bg.Ped.Weapons.HasWeapon((WeaponHash)bg.PrimaryWeapon))
                    {
                        bg.Ped.Weapons.Give((WeaponHash)bg.PrimaryWeapon, 9999, false, true);
                    }
                    if (bg.SecondaryWeapon != 0 && !bg.Ped.Weapons.HasWeapon((WeaponHash)bg.SecondaryWeapon))
                    {
                        bg.Ped.Weapons.Give((WeaponHash)bg.SecondaryWeapon, 9999, false, true);
                    }
                    if (currentROE == RulesOfEngagement.Passive)
                    {
                        Function.Call(Hash.SET_CURRENT_PED_WEAPON, bg.Ped, unchecked((int)WeaponHash.Unarmed), true);
                    }
                    else if (bg.PrimaryWeapon != 0 && !isDriving)
                    {
                        Function.Call(Hash.SET_CURRENT_PED_WEAPON, bg.Ped, bg.PrimaryWeapon, true);
                    }
                }

                ApplyRulesOfEngagement(bg.Ped, isDriving);
            }

            if (currentROE == RulesOfEngagement.Offensive)
            {
                lastCombatScanMs = 0; // force immediate offensive scan
            }

            GTA.UI.Screen.ShowSubtitle("~g~Rules of Engagement: ~w~" + sel, 3000);
        }

        private bool IsGuardDrivingAssignedVehicle(Ped ped)
        {
            if (ped == null || !ped.Exists()) return false;
            if (driveSession != null && driveSession.Driver == ped) return true;
            if (convoyActive && ped.IsInVehicle())
            {
                Vehicle v = ped.CurrentVehicle;
                if (v != null && v.Exists() && v.Driver == ped) return true;
            }
            return false;
        }

        private void ApplyRulesOfEngagement(Ped ped, bool keepCurrentVehicleTask)
        {
            if (ped == null || !ped.Exists() || ped.IsDead) return;

            Ped player = Game.Player.Character;
            EnsureGuardRelationshipGroup(player);
            ped.RelationshipGroup = guardRelGroup;

            // Core group + non-flee setup
            Function.Call(Hash.SET_PED_FLEE_ATTRIBUTES, ped, 0, false);
            Function.Call(Hash.SET_PED_COMBAT_ATTRIBUTES, ped, 1, true);   // Can use vehicles
            Function.Call(Hash.SET_PED_COMBAT_ATTRIBUTES, ped, 2, true);   // Can do drivebys
            Function.Call(Hash.SET_PED_COMBAT_ATTRIBUTES, ped, 3, true);   // Can leave vehicle
            Function.Call(Hash.SET_PED_COMBAT_ATTRIBUTES, ped, 17, false); // Not always flee

            if (currentROE == RulesOfEngagement.Passive)
            {
                Function.Call(Hash.SET_BLOCKING_OF_NON_TEMPORARY_EVENTS, ped, true);
                ped.BlockPermanentEvents = true;
                Function.Call(Hash.SET_PED_COMBAT_ABILITY, ped, 0);
                Function.Call(Hash.SET_PED_COMBAT_ATTRIBUTES, ped, 46, false);
                Function.Call(Hash.SET_PED_COMBAT_ATTRIBUTES, ped, 5, false);
                if (!keepCurrentVehicleTask)
                {
                    ped.Task.ClearAll();
                    Function.Call(Hash.SET_CURRENT_PED_WEAPON, ped, unchecked((int)WeaponHash.Unarmed), true);
                }
            }
            else if (currentROE == RulesOfEngagement.Offensive)
            {
                Function.Call(Hash.SET_BLOCKING_OF_NON_TEMPORARY_EVENTS, ped, false);
                ped.BlockPermanentEvents = false;
                Function.Call(Hash.SET_PED_COMBAT_ABILITY, ped, 2);   // Professional
                Function.Call(Hash.SET_PED_COMBAT_RANGE, ped, 2);     // Far
                Function.Call(Hash.SET_PED_COMBAT_MOVEMENT, ped, 3);  // Aggressive / Will advance aggressively
                Function.Call(Hash.SET_PED_COMBAT_ATTRIBUTES, ped, 5, true);  // Fight armed when unarmed
                Function.Call(Hash.SET_PED_COMBAT_ATTRIBUTES, ped, 46, true); // Always fight
                Function.Call(Hash.SET_PED_COMBAT_ATTRIBUTES, ped, 52, true); // Ignore traffic when fighting
                if (!keepCurrentVehicleTask)
                {
                    ped.Task.ClearAll();
                }
            }
            else if (currentROE == RulesOfEngagement.MeleeOnly)
            {
                Function.Call(Hash.SET_BLOCKING_OF_NON_TEMPORARY_EVENTS, ped, false);
                ped.BlockPermanentEvents = false;
                Function.Call(Hash.SET_PED_COMBAT_ABILITY, ped, 2);
                Function.Call(Hash.SET_PED_COMBAT_RANGE, ped, 0);     // Near
                Function.Call(Hash.SET_PED_COMBAT_MOVEMENT, ped, 3);  // Will advance
                Function.Call(Hash.SET_PED_COMBAT_ATTRIBUTES, ped, 5, true);
                Function.Call(Hash.SET_PED_COMBAT_ATTRIBUTES, ped, 46, true);
                if (!keepCurrentVehicleTask)
                {
                    ped.Task.ClearAll();
                }
            }
            else // Defensive
            {
                Function.Call(Hash.SET_BLOCKING_OF_NON_TEMPORARY_EVENTS, ped, false);
                ped.BlockPermanentEvents = false;
                Function.Call(Hash.SET_PED_COMBAT_ABILITY, ped, 2);
                Function.Call(Hash.SET_PED_COMBAT_RANGE, ped, 1);     // Medium
                Function.Call(Hash.SET_PED_COMBAT_MOVEMENT, ped, 1);  // Defensive
                Function.Call(Hash.SET_PED_COMBAT_ATTRIBUTES, ped, 5, true);
                Function.Call(Hash.SET_PED_COMBAT_ATTRIBUTES, ped, 46, true);
                if (!keepCurrentVehicleTask)
                {
                    ped.Task.ClearAll();
                }
            }
        }

        private void SpawnBodyguard(BodyguardConfig cfg)
        {
            try
            {
                if (Game.Player.Money < cfg.Price)
                {
                    Notify("~r~Insufficient funds! Need $" + cfg.Price);
                    return;
                }
                if (activeBodyguards.Count >= 7)
                {
                    Notify("~r~Maximum bodyguard limit reached! (7/7)");
                    return;
                }

                int modelHash = cfg.PedModel;
                if (cfg.ModelVariants != null && cfg.ModelVariants.Length > 0)
                {
                    modelHash = cfg.ModelVariants[rng.Next(cfg.ModelVariants.Length)];
                }

                Model m = new Model(modelHash);
                if (!m.IsInCdImage || !m.IsValid)
                {
                    Notify("~r~Invalid bodyguard model!");
                    return;
                }

                Ped player = Game.Player.Character;
                Vector3 pos = player.Position.Around(5.0f);
                Ped guard = World.CreatePed(m, pos);
                if (guard == null || !guard.Exists())
                {
                    Notify("~r~Failed to spawn bodyguard!");
                    return;
                }

                guard.MaxHealth = cfg.Health;
                guard.Health = cfg.Health;
                guard.Armor = 100;

                if (cfg.PrimaryWeapon != 0)
                {
                    guard.Weapons.Give((WeaponHash)cfg.PrimaryWeapon, 9999, true, true);
                }
                if (cfg.SecondaryWeapon != 0)
                {
                    guard.Weapons.Give((WeaponHash)cfg.SecondaryWeapon, 9999, false, true);
                }

                EnsureGuardRelationshipGroup(player);
                guard.RelationshipGroup = guardRelGroup;

                int playerGroup = Function.Call<int>(Hash.GET_PED_GROUP_INDEX, player);
                Function.Call(Hash.SET_PED_AS_GROUP_MEMBER, guard, playerGroup);
                Function.Call(Hash.SET_PED_NEVER_LEAVES_GROUP, guard, true);
                Function.Call(Hash.SET_PED_CAN_TELEPORT_TO_GROUP_LEADER, guard, playerGroup, true);
                Function.Call(Hash.SET_PED_CONFIG_FLAG, guard, 17, true);
                Function.Call(Hash.SET_PED_CONFIG_FLAG, guard, 24, true);
                Function.Call(Hash.SET_PED_CONFIG_FLAG, guard, 35, false);
                Function.Call(Hash.SET_PED_CONFIG_FLAG, guard, 281, true);
                Function.Call(Hash.SET_PED_CONFIG_FLAG, guard, 374, true);
                guard.KeepTaskWhenMarkedAsNoLongerNeeded = true;

                if (currentROE == RulesOfEngagement.MeleeOnly)
                {
                    guard.Weapons.RemoveAll();
                    guard.Weapons.Give(WeaponHash.Unarmed, 1, true, true);
                }
                else if (currentROE == RulesOfEngagement.Passive)
                {
                    Function.Call(Hash.SET_CURRENT_PED_WEAPON, guard, unchecked((int)WeaponHash.Unarmed), true);
                }

                ApplyRulesOfEngagement(guard, false);

                if (holdPositionActive)
                {
                    guard.Task.StandStill(-1);
                    Function.Call(Hash.SET_PED_KEEP_TASK, guard, true);
                }

                Blip blip = guard.AddBlip();
                blip.Color = BlipColor.Blue;
                blip.Scale = 0.55f;
                blip.Name = "Bodyguard";
                blip.IsShortRange = true;

                activeBodyguards.Add(new ActiveBodyguard
                {
                    Ped = guard,
                    Blip = blip,
                    PrimaryWeapon = cfg.PrimaryWeapon,
                    SecondaryWeapon = cfg.SecondaryWeapon,
                    NextIdleAnimTime = DateTime.UtcNow.AddSeconds(rng.Next(6, 15)),
                    IdleAnimEndTime = DateTime.MinValue,
                    AssignedVehicleHandle = 0,
                    LastTaskRefreshMs = 0
                });

                Game.Player.Money -= cfg.Price;
                GTA.UI.Screen.ShowSubtitle(string.Format("~g~{0} hired! ({1}/7)", cfg.Name, activeBodyguards.Count), 3000);
            }
            catch (Exception ex)
            {
                Notify("~r~Spawn error: " + ex.Message);
            }
        }

        private void DispatchVehicleArrival(VehicleConfig vc)
        {
            try
            {
                if (Game.Player.Money < vc.Price)
                {
                    Notify("~r~Insufficient funds! Need $" + vc.Price);
                    return;
                }

                Model vehModel = new Model(vc.Model);
                if (!vehModel.IsInCdImage || !vehModel.IsValid)
                {
                    Notify("~r~Invalid vehicle model!");
                    return;
                }

                bool isAir = vc.IsAir || vehModel.IsHelicopter || vehModel.IsPlane;
                if (isAir)
                {
                    DispatchAirArrival(vc, vehModel);
                }
                else
                {
                    DispatchGroundArrival(vc, vehModel);
                }
            }
            catch (Exception ex)
            {
                Notify("~r~Vehicle dispatch error: " + ex.Message);
            }
        }

        private void DispatchGroundArrival(VehicleConfig vc, Model vehModel)
        {
            Ped player = Game.Player.Character;
            Vector3 pPos = player.Position;

            double angle = rng.NextDouble() * Math.PI * 2.0;
            float dist = 165.0f;
            Vector3 probe = pPos + new Vector3((float)Math.Cos(angle) * dist, (float)Math.Sin(angle) * dist, 0f);
            Vector3 roadPos = World.GetNextPositionOnStreet(probe);
            if (roadPos == Vector3.Zero || roadPos.DistanceTo(pPos) < 60.0f)
            {
                roadPos = World.GetNextPositionOnStreet(pPos + new Vector3((float)Math.Cos(angle + 1.5) * 140.0f, (float)Math.Sin(angle + 1.5) * 140.0f, 0f));
            }
            if (roadPos == Vector3.Zero)
            {
                roadPos = pPos.Around(90.0f);
            }

            float heading = (float)(Math.Atan2(pPos.X - roadPos.X, pPos.Y - roadPos.Y) * (-180.0 / Math.PI));
            Vehicle veh = World.CreateVehicle(vehModel, roadPos, heading);
            if (veh == null || !veh.Exists())
            {
                Notify("~r~Failed to dispatch " + vc.Name + "!");
                return;
            }

            Function.Call(Hash.SET_VEHICLE_COLOURS, veh, 0, 0);
            Function.Call(Hash.SET_VEHICLE_EXTRA_COLOURS, veh, 0, 0);
            Function.Call(Hash.SET_VEHICLE_MOD_KIT, veh, 0);
            veh.Mods.WindowTint = VehicleWindowTint.PureBlack;
            veh.LockStatus = VehicleLockStatus.Unlocked;
            veh.IsEngineRunning = true;

            Model driverModel = new Model(PedHash.CiaSec01SMM);
            Ped driver = World.CreatePed(driverModel, roadPos + new Vector3(2f, 2f, 0f));
            if (driver == null || !driver.Exists())
            {
                veh.Delete();
                Notify("~r~Failed to spawn delivery driver!");
                return;
            }

            EnsureGuardRelationshipGroup(player);
            driver.RelationshipGroup = guardRelGroup;
            driver.SetIntoVehicle(veh, VehicleSeat.Driver);
            driver.IsInvincible = true;
            driver.BlockPermanentEvents = true;
            Function.Call(Hash.SET_PED_KEEP_TASK, driver, true);
            Function.Call(Hash.SET_PED_FLEE_ATTRIBUTES, driver, 0, false);

            if (veh.HasSiren)
            {
                veh.IsSirenActive = true;
            }

            Function.Call(Hash.TASK_VEHICLE_DRIVE_TO_COORD_LONGRANGE,
                driver, veh, pPos.X, pPos.Y, pPos.Z, 32.0f, 786468, 12.0f);

            Blip blip = veh.AddBlip();
            blip.Color = BlipColor.BlueLight;
            blip.Scale = 0.7f;
            blip.Name = "Incoming: " + vc.Name;
            blip.IsShortRange = false;

            groundDeliveries.Add(new IncomingGroundDelivery
            {
                Vehicle = veh,
                Driver = driver,
                Blip = blip,
                Name = vc.Name,
                LastTargetPos = pPos,
                SpawnedAtMs = Game.GameTime,
                LastRetaskMs = Game.GameTime,
                StuckSinceMs = 0,
                Arrived = false,
                ArrivedAtMs = 0
            });

            Game.Player.Money -= vc.Price;
            GTA.UI.Screen.ShowSubtitle("~b~" + vc.Name + " ~w~dispatched! En route to your location...", 3500);
        }

        private void DispatchAirArrival(VehicleConfig vc, Model vehModel)
        {
            Ped player = Game.Player.Character;
            Vector3 pPos = player.Position;
            bool isJet = vehModel.IsPlane;
            bool isHeli = vehModel.IsHelicopter;

            double angle = rng.NextDouble() * Math.PI * 2.0;
            float spawnDist = isJet ? 440.0f : 360.0f;
            float spawnAlt = isJet ? 185.0f : 115.0f;
            Vector3 spawnPos = new Vector3(
                pPos.X + (float)Math.Cos(angle) * spawnDist,
                pPos.Y + (float)Math.Sin(angle) * spawnDist,
                pPos.Z + spawnAlt);

            float dx = pPos.X - spawnPos.X;
            float dy = pPos.Y - spawnPos.Y;
            float headingToPlayer = (float)(Math.Atan2(-dx, dy) * (180.0 / Math.PI));

            Vehicle veh = World.CreateVehicle(vehModel, spawnPos, headingToPlayer);
            if (veh == null || !veh.Exists())
            {
                Notify("~r~Failed to dispatch " + vc.Name + "!");
                return;
            }

            Function.Call(Hash.SET_VEHICLE_COLOURS, veh, 0, 0);
            Function.Call(Hash.SET_VEHICLE_MOD_KIT, veh, 0);
            Function.Call(Hash.SET_VEHICLE_ENGINE_ON, veh, true, true, false);
            veh.LockStatus = VehicleLockStatus.Unlocked;

            if (isHeli)
            {
                Function.Call(Hash.SET_HELI_BLADES_FULL_SPEED, veh);
            }
            else if (isJet)
            {
                Function.Call(Hash.CONTROL_LANDING_GEAR, veh, 3); // retract gear
                Function.Call(Hash.SET_VEHICLE_FORWARD_SPEED, veh, 65.0f);
            }

            Model pilotModel = new Model(PedHash.Blackops01SMY);
            Ped pilot = World.CreatePed(pilotModel, spawnPos + new Vector3(0f, 0f, 3f));
            if (pilot == null || !pilot.Exists())
            {
                veh.Delete();
                Notify("~r~Failed to spawn air pilot!");
                return;
            }

            EnsureGuardRelationshipGroup(player);
            pilot.RelationshipGroup = guardRelGroup;
            pilot.SetIntoVehicle(veh, VehicleSeat.Driver);
            pilot.BlockPermanentEvents = true;
            Function.Call(Hash.SET_PED_KEEP_TASK, pilot, true);
            Function.Call(Hash.SET_PED_FLEE_ATTRIBUTES, pilot, 0, false);
            Function.Call(Hash.SET_PED_COMBAT_ABILITY, pilot, 2);
            Function.Call(Hash.SET_PED_COMBAT_ATTRIBUTES, pilot, 46, true);
            Function.Call(Hash.SET_PED_COMBAT_ATTRIBUTES, pilot, 2, true);
            Function.Call(Hash.SET_PED_FIRING_PATTERN, pilot, unchecked((int)0xC6EE6B4Cu)); // full auto

            bool wantsLanding = !isJet && currentAirMode == AirArrivalMode.LandAndDeliver;

            Blip blip = veh.AddBlip();
            blip.Sprite = isJet ? BlipSprite.Jet : BlipSprite.Helicopter;
            blip.Color = BlipColor.Blue;
            blip.Scale = 0.75f;
            blip.Name = wantsLanding ? ("Incoming Chopper: " + vc.Name) : ("Air Support: " + vc.Name);
            blip.IsShortRange = false;

            var air = new ActiveAirSupport
            {
                Vehicle = veh,
                Pilot = pilot,
                Blip = blip,
                Name = vc.Name,
                IsJet = isJet,
                WantsLanding = wantsLanding,
                LandingOrdered = false,
                LandedAndHandedOver = false,
                LandingSpot = Vector3.Zero,
                LastOrderMs = 0,
                LastTargetHandle = 0,
                SpawnedAtMs = Game.GameTime
            };

            activeAirUnits.Add(air);
            IssueAirUnitOrder(air, player);

            Game.Player.Money -= vc.Price;
            if (wantsLanding)
            {
                GTA.UI.Screen.ShowSubtitle("~b~" + vc.Name + " ~w~inbound to land near you!", 3500);
            }
            else
            {
                GTA.UI.Screen.ShowSubtitle("~b~" + vc.Name + " ~w~air support inbound from the skies!", 3500);
            }
        }

        private void IssueAirUnitOrder(ActiveAirSupport air, Ped player)
        {
            if (air == null || air.Vehicle == null || !air.Vehicle.Exists() || air.Pilot == null || !air.Pilot.Exists() || air.Pilot.IsDead)
                return;

            Vector3 pPos = player.Position;
            Entity playerEntity = player.IsInVehicle() ? (Entity)player.CurrentVehicle : (Entity)player;
            Ped targetEnemy = null;

            if (!air.WantsLanding && currentROE != RulesOfEngagement.Passive)
            {
                targetEnemy = FindPriorityEnemyForAir(air.Vehicle.Position, player, currentROE == RulesOfEngagement.Offensive ? 240.0f : 150.0f, currentROE == RulesOfEngagement.Offensive);
            }

            if (air.IsJet)
            {
                Function.Call(Hash.SET_VEHICLE_ENGINE_ON, air.Vehicle, true, true, false);
                Function.Call(Hash.CONTROL_LANDING_GEAR, air.Vehicle, 3);
                if (air.Vehicle.Speed < 30.0f)
                {
                    Function.Call(Hash.SET_VEHICLE_FORWARD_SPEED, air.Vehicle, 55.0f);
                }

                if (targetEnemy != null && targetEnemy.Exists() && !targetEnemy.IsDead)
                {
                    Vector3 tPos = targetEnemy.Position;
                    Entity tgtEnt = targetEnemy.IsInVehicle() ? (Entity)targetEnemy.CurrentVehicle : (Entity)targetEnemy;
                    Vehicle tgtVeh = targetEnemy.IsInVehicle() ? targetEnemy.CurrentVehicle : null;
                    Ped tgtPed = targetEnemy.IsInVehicle() ? null : targetEnemy;
                    // Mode 6 = Attack
                    Function.Call(Hash.TASK_PLANE_MISSION, air.Pilot, air.Vehicle, tgtVeh, tgtPed,
                        tPos.X, tPos.Y, tPos.Z + 25.0f, 6, 85.0f, 0.0f, 0.0f, 180.0f, 70.0f, 1);
                    air.LastTargetHandle = tgtEnt.Handle;
                }
                else
                {
                    // Mode 9 = Follow / Circle escort overhead
                    Vehicle pVeh = player.IsInVehicle() ? player.CurrentVehicle : null;
                    Ped pPed = player.IsInVehicle() ? null : player;
                    Function.Call(Hash.TASK_PLANE_MISSION, air.Pilot, air.Vehicle, pVeh, pPed,
                        pPos.X, pPos.Y, pPos.Z + 110.0f, 9, 75.0f, 60.0f, 0.0f, 200.0f, 85.0f, 1);
                    air.LastTargetHandle = 0;
                }
            }
            else
            {
                // Helicopter
                Function.Call(Hash.SET_VEHICLE_ENGINE_ON, air.Vehicle, true, true, false);
                Function.Call(Hash.SET_HELI_BLADES_FULL_SPEED, air.Vehicle);

                if (air.WantsLanding && !air.LandedAndHandedOver)
                {
                    float dist2d = new Vector2(air.Vehicle.Position.X - pPos.X, air.Vehicle.Position.Y - pPos.Y).Length();
                    if (air.LandingSpot == Vector3.Zero || air.LandingSpot.DistanceTo(pPos) > 65.0f)
                    {
                        Vector3 road = World.GetNextPositionOnStreet(pPos.Around(18.0f));
                        air.LandingSpot = (road != Vector3.Zero && road.DistanceTo(pPos) < 48.0f) ? road : pPos.Around(16.0f);
                    }

                    if (dist2d > 55.0f && !air.LandingOrdered)
                    {
                        // Mode 4 = GoTo coord fast
                        Function.Call(Hash.TASK_HELI_MISSION, air.Pilot, air.Vehicle, 0, 0,
                            air.LandingSpot.X, air.LandingSpot.Y, air.LandingSpot.Z + 28.0f, 4, 42.0f, 25.0f, -1.0f, 40, 20, -1.0f, 0);
                    }
                    else
                    {
                        air.LandingOrdered = true;
                        // Mode 19 = Land near spot
                        Function.Call(Hash.TASK_HELI_MISSION, air.Pilot, air.Vehicle, 0, 0,
                            air.LandingSpot.X, air.LandingSpot.Y, air.LandingSpot.Z, 19, 18.0f, 8.0f, -1.0f, 25, 1, -1.0f, 32);
                    }
                }
                else if (targetEnemy != null && targetEnemy.Exists() && !targetEnemy.IsDead)
                {
                    Vector3 tPos = targetEnemy.Position;
                    Vehicle tgtVeh = targetEnemy.IsInVehicle() ? targetEnemy.CurrentVehicle : null;
                    Ped tgtPed = targetEnemy.IsInVehicle() ? null : targetEnemy;
                    // Mode 6 = Attack
                    Function.Call(Hash.TASK_HELI_MISSION, air.Pilot, air.Vehicle, tgtVeh, tgtPed,
                        tPos.X, tPos.Y, tPos.Z + 28.0f, 6, 40.0f, 25.0f, -1.0f, 45, 25, -1.0f, 0);
                    air.LastTargetHandle = targetEnemy.Handle;
                }
                else
                {
                    // Mode 9 = Follow / Escort overhead
                    Vehicle pVeh = player.IsInVehicle() ? player.CurrentVehicle : null;
                    Ped pPed = player.IsInVehicle() ? null : player;
                    Function.Call(Hash.TASK_HELI_MISSION, air.Pilot, air.Vehicle, pVeh, pPed,
                        pPos.X, pPos.Y, pPos.Z + 45.0f, 9, 45.0f, 30.0f, -1.0f, 55, 30, -1.0f, 0);
                    air.LastTargetHandle = 0;
                }
            }

            air.LastOrderMs = Game.GameTime;
        }

        private void ProcessDeliveriesAndAirSupport()
        {
            int now = Game.GameTime;
            Ped player = Game.Player.Character;
            Vector3 pPos = player.Position;

            // 1. Ground deliveries
            for (int i = groundDeliveries.Count - 1; i >= 0; i--)
            {
                IncomingGroundDelivery d = groundDeliveries[i];
                if (d.Vehicle == null || !d.Vehicle.Exists() || d.Vehicle.IsDead)
                {
                    CleanupGroundDelivery(d);
                    groundDeliveries.RemoveAt(i);
                    continue;
                }

                if (!d.Arrived)
                {
                    if (d.Driver == null || !d.Driver.Exists() || d.Driver.IsDead)
                    {
                        FinalizeGroundDelivery(d);
                        groundDeliveries.RemoveAt(i);
                        continue;
                    }

                    float dist = d.Vehicle.Position.DistanceTo(pPos);
                    if (dist <= 18.0f)
                    {
                        d.Arrived = true;
                        d.ArrivedAtMs = now;
                        Function.Call(Hash.BRING_VEHICLE_TO_HALT, d.Vehicle, 6.0f, 2, false);
                        Function.Call(Hash.START_VEHICLE_HORN, d.Vehicle, 350, Function.Call<int>(Hash.GET_HASH_KEY, "HELDDOWN"), false);
                        d.Driver.Task.LeaveVehicle(d.Vehicle, true);
                        GTA.UI.Screen.ShowSubtitle("~g~" + d.Name + " has arrived!", 3000);
                        continue;
                    }

                    // Re-route if player moved significantly
                    if (d.LastTargetPos.DistanceTo(pPos) > 22.0f && now - d.LastRetaskMs > 2000)
                    {
                        Function.Call(Hash.TASK_VEHICLE_DRIVE_TO_COORD_LONGRANGE,
                            d.Driver, d.Vehicle, pPos.X, pPos.Y, pPos.Z, 32.0f, 786468, 12.0f);
                        d.LastTargetPos = pPos;
                        d.LastRetaskMs = now;
                    }

                    // Anti-stuck check
                    if (d.Vehicle.Speed < 1.5f)
                    {
                        if (d.StuckSinceMs == 0) d.StuckSinceMs = now;
                        else if (now - d.StuckSinceMs > 6500 && dist > 30.0f)
                        {
                            Vector3 closerRoad = World.GetNextPositionOnStreet(pPos.Around(65.0f));
                            if (closerRoad != Vector3.Zero)
                            {
                                d.Vehicle.PositionNoOffset = closerRoad;
                                d.Driver.SetIntoVehicle(d.Vehicle, VehicleSeat.Driver);
                                Function.Call(Hash.TASK_VEHICLE_DRIVE_TO_COORD_LONGRANGE,
                                    d.Driver, d.Vehicle, pPos.X, pPos.Y, pPos.Z, 32.0f, 786468, 12.0f);
                                d.LastTargetPos = pPos;
                                d.LastRetaskMs = now;
                            }
                            d.StuckSinceMs = 0;
                        }
                    }
                    else
                    {
                        d.StuckSinceMs = 0;
                    }
                }
                else
                {
                    if (!d.Driver.IsInVehicle() || now - d.ArrivedAtMs > 3000)
                    {
                        FinalizeGroundDelivery(d);
                        groundDeliveries.RemoveAt(i);
                    }
                }
            }

            // 2. Active Air Support (Choppers & Fighter Jets)
            if (now - lastAirProcessMs >= 1200)
            {
                lastAirProcessMs = now;
                for (int i = activeAirUnits.Count - 1; i >= 0; i--)
                {
                    ActiveAirSupport air = activeAirUnits[i];
                    if (air.Vehicle == null || !air.Vehicle.Exists() || air.Vehicle.IsDead)
                    {
                        if (air.Blip != null && air.Blip.Exists()) air.Blip.Delete();
                        if (air.Pilot != null && air.Pilot.Exists()) air.Pilot.MarkAsNoLongerNeeded();
                        activeAirUnits.RemoveAt(i);
                        continue;
                    }

                    if (air.LandedAndHandedOver) continue;

                    if (air.Pilot == null || !air.Pilot.Exists() || air.Pilot.IsDead)
                    {
                        if (air.Blip != null && air.Blip.Exists()) air.Blip.Color = BlipColor.Blue;
                        activeAirUnits.RemoveAt(i);
                        continue;
                    }

                    // Check if landed chopper finished touching down
                    if (air.WantsLanding && air.LandingOrdered)
                    {
                        float agl = air.Vehicle.HeightAboveGround;
                        if (agl < 2.2f && air.Vehicle.Speed < 2.0f)
                        {
                            air.LandedAndHandedOver = true;
                            air.Pilot.Task.LeaveVehicle(air.Vehicle, true);
                            air.Pilot.MarkAsNoLongerNeeded();
                            air.Pilot = null;
                            if (air.Blip != null && air.Blip.Exists())
                            {
                                air.Blip.Color = BlipColor.Blue;
                                air.Blip.Name = air.Name;
                            }
                            activeVehicles.Add(new ActiveVehicle { Vehicle = air.Vehicle, Blip = air.Blip, Name = air.Name });
                            activeAirUnits.RemoveAt(i);
                            GTA.UI.Screen.ShowSubtitle("~g~" + air.Name + " landed and ready for pickup!", 3000);
                            continue;
                        }
                    }

                    // Ensure pilot didn't fall out; keep air unit moving actively
                    if (!air.Pilot.IsInVehicle(air.Vehicle))
                    {
                        air.Pilot.SetIntoVehicle(air.Vehicle, VehicleSeat.Driver);
                    }

                    IssueAirUnitOrder(air, player);
                }
            }
        }

        private void FinalizeGroundDelivery(IncomingGroundDelivery d)
        {
            if (d.Driver != null && d.Driver.Exists())
            {
                if (d.Driver.IsInVehicle(d.Vehicle))
                {
                    d.Driver.Task.LeaveVehicle(d.Vehicle, true);
                }
                d.Driver.IsInvincible = false;
                d.Driver.BlockPermanentEvents = false;
                d.Driver.Task.Wander();
                d.Driver.MarkAsNoLongerNeeded();
            }

            if (d.Vehicle != null && d.Vehicle.Exists())
            {
                if (d.Vehicle.HasSiren) d.Vehicle.IsSirenActive = false;
                d.Vehicle.LockStatus = VehicleLockStatus.Unlocked;
                if (d.Blip != null && d.Blip.Exists())
                {
                    d.Blip.Color = BlipColor.Blue;
                    d.Blip.Scale = 0.6f;
                    d.Blip.Name = d.Name;
                    d.Blip.IsShortRange = true;
                }
                activeVehicles.Add(new ActiveVehicle { Vehicle = d.Vehicle, Blip = d.Blip, Name = d.Name });
            }
            else if (d.Blip != null && d.Blip.Exists())
            {
                d.Blip.Delete();
            }
        }

        private void CleanupGroundDelivery(IncomingGroundDelivery d)
        {
            if (d.Blip != null && d.Blip.Exists()) d.Blip.Delete();
            if (d.Driver != null && d.Driver.Exists()) d.Driver.Delete();
        }

        private void DismissAllAirSupport()
        {
            int count = activeAirUnits.Count;
            for (int i = activeAirUnits.Count - 1; i >= 0; i--)
            {
                ActiveAirSupport air = activeAirUnits[i];
                if (air.Blip != null && air.Blip.Exists()) air.Blip.Delete();
                if (air.Pilot != null && air.Pilot.Exists()) air.Pilot.Delete();
                if (air.Vehicle != null && air.Vehicle.Exists()) air.Vehicle.Delete();
            }
            activeAirUnits.Clear();
            GTA.UI.Screen.ShowSubtitle(count > 0 ? "~y~Dismissed " + count + " air support unit(s)." : "~y~No active air support units.", 2500);
        }

        private Ped FindPriorityEnemyForAir(Vector3 fromPos, Ped player, float radius, bool allowNonAggressiveScan)
        {
            Ped best = null;
            float bestDist = float.MaxValue;
            Ped[] peds = World.GetNearbyPeds(player.Position, radius);
            foreach (Ped p in peds)
            {
                if (p == null || !p.Exists() || p.IsDead || p == player) continue;
                if (IsFriendlyPed(p, player)) continue;

                bool attackingPlayer = p.IsInCombatAgainst(player);
                bool attackingGuard = false;
                if (!attackingPlayer)
                {
                    foreach (ActiveBodyguard bg in activeBodyguards)
                    {
                        if (bg.Ped != null && bg.Ped.Exists() && !bg.Ped.IsDead && p.IsInCombatAgainst(bg.Ped))
                        {
                            attackingGuard = true;
                            break;
                        }
                    }
                }

                if (!attackingPlayer && !attackingGuard)
                {
                    if (!allowNonAggressiveScan) continue;
                    // In Offensive mode: prioritize armed peds / hostile enemies or cops if wanted
                    bool isCop = p.Model.Hash == unchecked((int)PedHash.Cop01SMY) || p.Model.Hash == unchecked((int)PedHash.Cop01SFY) ||
                                 p.Model.Hash == unchecked((int)PedHash.Sheriff01SMY) || p.Model.Hash == unchecked((int)PedHash.Swat01SMY);
                    bool armed = Function.Call<bool>(Hash.IS_PED_ARMED, p, 7);
                    if (!p.IsInCombat && !armed && !(isCop && Game.Player.Wanted.WantedLevel > 0))
                    {
                        continue;
                    }
                }

                float d = p.Position.DistanceTo(fromPos);
                if (d < bestDist)
                {
                    bestDist = d;
                    best = p;
                }
            }
            return best;
        }

        private bool IsFriendlyPed(Ped p, Ped player)
        {
            if (p == null || !p.Exists()) return true;
            if (p == player) return true;
            if (guardRelGroupInitialized && p.RelationshipGroup == guardRelGroup) return true;
            if (p.RelationshipGroup == player.RelationshipGroup) return true;
            foreach (ActiveBodyguard bg in activeBodyguards)
            {
                if (bg.Ped == p) return true;
            }
            foreach (ActiveAirSupport air in activeAirUnits)
            {
                if (air.Pilot == p) return true;
            }
            return false;
        }

        private void ToggleConvoyMode()
        {
            convoyActive = !convoyActive;
            if (!convoyActive)
            {
                foreach (ActiveBodyguard bg in activeBodyguards)
                {
                    bg.AssignedVehicleHandle = 0;
                    if (bg.Ped == null || !bg.Ped.Exists() || bg.Ped.IsDead) continue;
                    if (driveSession != null && driveSession.Driver == bg.Ped) continue;
                    if (bg.Ped.IsInVehicle() && bg.Ped.CurrentVehicle != null && bg.Ped.CurrentVehicle.Driver == bg.Ped)
                    {
                        bg.Ped.Task.ClearAll();
                    }
                    ApplyRulesOfEngagement(bg.Ped, false);
                }
                convoyModeItem.SetRightLabel("~r~OFF");
                GTA.UI.Screen.ShowSubtitle("~r~Convoy mode disabled.", 3000);
            }
            else
            {
                lastConvoyProcessMs = 0;
                convoyModeItem.SetRightLabel("~g~ON");
                GTA.UI.Screen.ShowSubtitle("~g~Convoy mode enabled - guards will board vehicles & escort you.", 3000);
            }
        }

        private void ProcessConvoyMode()
        {
            if (!convoyActive) return;

            int now = Game.GameTime;
            if (now - lastConvoyProcessMs < 350) return;
            lastConvoyProcessMs = now;

            Ped player = Game.Player.Character;
            Vehicle playerVeh = player.IsInVehicle() ? player.CurrentVehicle : null;
            Vehicle driveVeh = (driveSession != null) ? driveSession.SessionVehicle : null;

            // Collect vehicles currently driven by convoy bodyguards
            var convoyDrivenVehicles = new List<Vehicle>();
            foreach (ActiveBodyguard bg in activeBodyguards)
            {
                if (bg.Ped == null || !bg.Ped.Exists() || bg.Ped.IsDead) continue;
                if (bg.Ped.IsInVehicle())
                {
                    Vehicle v = bg.Ped.CurrentVehicle;
                    if (v != null && v.Exists() && !v.IsDead && v != playerVeh && v != driveVeh && v.Driver == bg.Ped)
                    {
                        if (!convoyDrivenVehicles.Contains(v)) convoyDrivenVehicles.Add(v);
                    }
                }
            }

            foreach (ActiveBodyguard bg in activeBodyguards)
            {
                Ped ped = bg.Ped;
                if (ped == null || !ped.Exists() || ped.IsDead) continue;
                if (driveSession != null && driveSession.Driver == ped) continue;
                if (holdPositionActive) continue;

                // Case A: Already inside a vehicle
                if (ped.IsInVehicle())
                {
                    Vehicle veh = ped.CurrentVehicle;
                    if (veh == null || !veh.Exists() || veh.IsDead) continue;

                    // If sitting in player's own car or driveSession car, stay put
                    if (veh == playerVeh || veh == driveVeh) continue;

                    // Only the driver controls vehicle movement
                    if (veh.Driver == ped)
                    {
                        // Handle Aircraft properly instead of TASK_VEHICLE_FOLLOW!
                        if (veh.Model.IsHelicopter)
                        {
                            Function.Call(Hash.SET_VEHICLE_ENGINE_ON, veh, true, true, false);
                            Function.Call(Hash.SET_HELI_BLADES_FULL_SPEED, veh);
                            if (now - bg.LastTaskRefreshMs >= 1500)
                            {
                                bg.LastTaskRefreshMs = now;
                                Ped enemy = (currentROE == RulesOfEngagement.Offensive || currentROE == RulesOfEngagement.Defensive)
                                    ? FindPriorityEnemyForAir(veh.Position, player, 180.0f, currentROE == RulesOfEngagement.Offensive)
                                    : null;
                                if (enemy != null)
                                {
                                    Vehicle eVeh = enemy.IsInVehicle() ? enemy.CurrentVehicle : null;
                                    Ped ePed = enemy.IsInVehicle() ? null : enemy;
                                    Function.Call(Hash.TASK_HELI_MISSION, ped, veh, eVeh, ePed,
                                        enemy.Position.X, enemy.Position.Y, enemy.Position.Z + 25.0f, 6, 40.0f, 20.0f, -1.0f, 45, 25, -1.0f, 0);
                                }
                                else
                                {
                                    Vehicle pVeh = playerVeh;
                                    Ped pPed = (playerVeh == null) ? player : null;
                                    Function.Call(Hash.TASK_HELI_MISSION, ped, veh, pVeh, pPed,
                                        player.Position.X, player.Position.Y, player.Position.Z + 45.0f, 9, 45.0f, 25.0f, -1.0f, 55, 30, -1.0f, 0);
                                }
                            }
                        }
                        else if (veh.Model.IsPlane)
                        {
                            Function.Call(Hash.SET_VEHICLE_ENGINE_ON, veh, true, true, false);
                            Function.Call(Hash.CONTROL_LANDING_GEAR, veh, 3);
                            if (veh.Speed < 30.0f) Function.Call(Hash.SET_VEHICLE_FORWARD_SPEED, veh, 55.0f);
                            if (now - bg.LastTaskRefreshMs >= 1500)
                            {
                                bg.LastTaskRefreshMs = now;
                                Ped enemy = (currentROE == RulesOfEngagement.Offensive || currentROE == RulesOfEngagement.Defensive)
                                    ? FindPriorityEnemyForAir(veh.Position, player, 220.0f, currentROE == RulesOfEngagement.Offensive)
                                    : null;
                                if (enemy != null)
                                {
                                    Vehicle eVeh = enemy.IsInVehicle() ? enemy.CurrentVehicle : null;
                                    Ped ePed = enemy.IsInVehicle() ? null : enemy;
                                    Function.Call(Hash.TASK_PLANE_MISSION, ped, veh, eVeh, ePed,
                                        enemy.Position.X, enemy.Position.Y, enemy.Position.Z + 25.0f, 6, 80.0f, 0.0f, 0.0f, 180.0f, 70.0f, 1);
                                }
                                else
                                {
                                    Vehicle pVeh = playerVeh;
                                    Ped pPed = (playerVeh == null) ? player : null;
                                    Function.Call(Hash.TASK_PLANE_MISSION, ped, veh, pVeh, pPed,
                                        player.Position.X, player.Position.Y, player.Position.Z + 110.0f, 9, 75.0f, 55.0f, 0.0f, 200.0f, 85.0f, 1);
                                }
                            }
                        }
                        else
                        {
                            // Ground vehicle escort
                            float distToPlayer = veh.Position.DistanceTo(player.Position);
                            if (playerVeh != null)
                            {
                                if (now - bg.LastTaskRefreshMs >= 2000 || !Function.Call<bool>(Hash.GET_IS_TASK_ACTIVE, ped, 151))
                                {
                                    bg.LastTaskRefreshMs = now;
                                    Function.Call(Hash.TASK_VEHICLE_FOLLOW, ped, veh, playerVeh, 38.0f, 786468, 12);
                                }
                            }
                            else
                            {
                                // Player is on foot: drive close and park instead of ramming player
                                if (distToPlayer > 24.0f)
                                {
                                    if (now - bg.LastTaskRefreshMs >= 2000)
                                    {
                                        bg.LastTaskRefreshMs = now;
                                        Vector3 targetStreet = World.GetNextPositionOnStreet(player.Position.Around(12.0f));
                                        if (targetStreet == Vector3.Zero) targetStreet = player.Position.Around(12.0f);
                                        Function.Call(Hash.TASK_VEHICLE_DRIVE_TO_COORD, ped, veh,
                                            targetStreet.X, targetStreet.Y, targetStreet.Z, 22.0f, 0, veh.Model.Hash, 786468, 8.0f, 1.0f);
                                    }
                                }
                                else if (veh.Speed > 2.0f)
                                {
                                    Function.Call(Hash.BRING_VEHICLE_TO_HALT, veh, 5.0f, 2, false);
                                }
                            }
                        }
                    }
                    continue;
                }

                // Case B: Guard is on foot -> board a convoy vehicle (without interrupting active boarding!)
                bool isEntering = Function.Call<bool>(Hash.GET_IS_TASK_ACTIVE, ped, 160) || ped.VehicleTryingToEnter != null;
                if (isEntering) continue;

                // 1. Try passenger seat in a vehicle already driven by another convoy guard
                Vehicle passengerVeh = FindConvoyVehicleWithFreePassengerSeat(convoyDrivenVehicles, ped, player.Position);
                if (passengerVeh != null)
                {
                    VehicleSeat freeSeat = GetFirstFreePassengerSeat(passengerVeh);
                    if (freeSeat != VehicleSeat.None)
                    {
                        bg.AssignedVehicleHandle = passengerVeh.Handle;
                        ped.Task.EnterVehicle(passengerVeh, freeSeat, 15000, 2.0f, EnterVehicleFlags.None);
                        continue;
                    }
                }

                // 2. Otherwise find nearest empty-driver vehicle (fleet first, then nearby unlocked ground vehicles)
                Vehicle driverVeh = FindNearestVehicleForConvoy(ped, playerVeh, driveVeh);
                if (driverVeh != null && driverVeh.IsSeatFree(VehicleSeat.Driver))
                {
                    bg.AssignedVehicleHandle = driverVeh.Handle;
                    if (!convoyDrivenVehicles.Contains(driverVeh)) convoyDrivenVehicles.Add(driverVeh);
                    ped.Task.EnterVehicle(driverVeh, VehicleSeat.Driver, 15000, 2.0f, EnterVehicleFlags.None);
                }
            }
        }

        private VehicleSeat GetFirstFreePassengerSeat(Vehicle veh)
        {
            VehicleSeat[] seats = { VehicleSeat.Passenger, VehicleSeat.LeftRear, VehicleSeat.RightRear };
            foreach (VehicleSeat s in seats)
            {
                if (veh.IsSeatFree(s)) return s;
            }
            return VehicleSeat.None;
        }

        private Vehicle FindConvoyVehicleWithFreePassengerSeat(List<Vehicle> convoyVehs, Ped ped, Vector3 playerPos)
        {
            Vehicle best = null;
            float bestDist = 75.0f;
            foreach (Vehicle v in convoyVehs)
            {
                if (v == null || !v.Exists() || v.IsDead) continue;
                if (v.Driver == null || !v.Driver.Exists()) continue;
                if (GetFirstFreePassengerSeat(v) == VehicleSeat.None) continue;
                float d = v.Position.DistanceTo(ped.Position);
                if (d < bestDist)
                {
                    bestDist = d;
                    best = v;
                }
            }
            return best;
        }

        private Vehicle FindNearestVehicleForConvoy(Ped ped, Vehicle playerVeh, Vehicle driveVeh)
        {
            Vehicle best = null;
            float bestDist = 85.0f;

            // Check fleet vehicles first
            foreach (ActiveVehicle av in activeVehicles)
            {
                Vehicle v = av.Vehicle;
                if (v == null || !v.Exists() || v.IsDead) continue;
                if (v == playerVeh || v == driveVeh) continue;
                if (!v.IsSeatFree(VehicleSeat.Driver)) continue;
                if (IsVehicleTargetedByOtherGuard(v, ped)) continue;
                float d = v.Position.DistanceTo(ped.Position);
                if (d < bestDist)
                {
                    bestDist = d;
                    best = v;
                }
            }

            if (best != null) return best;

            // Fallback: nearby unlocked empty vehicles
            Vehicle[] nearby = World.GetNearbyVehicles(ped.Position, 55.0f);
            foreach (Vehicle v in nearby)
            {
                if (v == null || !v.Exists() || v.IsDead) continue;
                if (v == playerVeh || v == driveVeh) continue;
                if (v.LockStatus != VehicleLockStatus.Unlocked && v.LockStatus != VehicleLockStatus.None) continue;
                if (!v.IsSeatFree(VehicleSeat.Driver)) continue;
                if (v.Occupants != null && v.Occupants.Length > 0) continue;
                if (IsVehicleTargetedByOtherGuard(v, ped)) continue;
                float d = v.Position.DistanceTo(ped.Position);
                if (d < bestDist)
                {
                    bestDist = d;
                    best = v;
                }
            }

            return best;
        }

        private bool IsVehicleTargetedByOtherGuard(Vehicle v, Ped self)
        {
            foreach (ActiveBodyguard bg in activeBodyguards)
            {
                if (bg.Ped == self || bg.Ped == null || !bg.Ped.Exists() || bg.Ped.IsDead) continue;
                if (bg.AssignedVehicleHandle == v.Handle) return true;
                if (bg.Ped.VehicleTryingToEnter == v) return true;
            }
            return false;
        }

        private void CheckBodyguardStatusAndCombat()
        {
            int now = Game.GameTime;
            Ped player = Game.Player.Character;

            if (now - lastStatusCheckMs >= 1000)
            {
                lastStatusCheckMs = now;
                for (int i = activeBodyguards.Count - 1; i >= 0; i--)
                {
                    ActiveBodyguard bg = activeBodyguards[i];
                    if (bg.Ped == null || !bg.Ped.Exists() || bg.Ped.IsDead)
                    {
                        if (bg.Blip != null && bg.Blip.Exists()) bg.Blip.Delete();
                        activeBodyguards.RemoveAt(i);
                        GTA.UI.Screen.ShowSubtitle(string.Format("~r~Bodyguard down! ({0}/7)", activeBodyguards.Count), 3000);
                    }
                }

                for (int i = activeVehicles.Count - 1; i >= 0; i--)
                {
                    ActiveVehicle av = activeVehicles[i];
                    if (av.Vehicle == null || !av.Vehicle.Exists() || av.Vehicle.IsDead)
                    {
                        if (av.Blip != null && av.Blip.Exists()) av.Blip.Delete();
                        activeVehicles.RemoveAt(i);
                    }
                }
            }

            // Fast ROE combat scanner (every 500ms) for Offensive guards (and Defensive retaliation)
            if (now - lastCombatScanMs < 500) return;
            lastCombatScanMs = now;

            if (holdPositionActive) return;
            if (currentROE != RulesOfEngagement.Offensive && currentROE != RulesOfEngagement.MeleeOnly && currentROE != RulesOfEngagement.Defensive)
                return;

            foreach (ActiveBodyguard bg in activeBodyguards)
            {
                Ped ped = bg.Ped;
                if (ped == null || !ped.Exists() || ped.IsDead) continue;
                if (IsGuardDrivingAssignedVehicle(ped)) continue; // Never yank convoy/session drivers out of their driving task!
                if (ped.IsInCombat) continue;

                Ped bestTarget = null;
                float bestDist = (currentROE == RulesOfEngagement.Offensive) ? 65.0f : 40.0f;
                Ped[] nearby = World.GetNearbyPeds(ped.Position, bestDist);
                foreach (Ped target in nearby)
                {
                    if (target == null || !target.Exists() || target.IsDead) continue;
                    if (IsFriendlyPed(target, player)) continue;

                    bool hostile = target.IsInCombatAgainst(player) || target.IsInCombatAgainst(ped);
                    if (!hostile)
                    {
                        if (currentROE != RulesOfEngagement.Offensive) continue;
                        // In Offensive mode: prioritize armed/hostile/wanted cops, otherwise closest non-friendly nearby ped
                        bool isCop = target.Model.Hash == unchecked((int)PedHash.Cop01SMY) || target.Model.Hash == unchecked((int)PedHash.Cop01SFY) ||
                                     target.Model.Hash == unchecked((int)PedHash.Sheriff01SMY) || target.Model.Hash == unchecked((int)PedHash.Swat01SMY);
                        if (target.IsInVehicle() && !target.IsInCombat && !(isCop && Game.Player.Wanted.WantedLevel > 0)) continue;
                    }

                    float d = target.Position.DistanceTo(ped.Position);
                    if (d < bestDist)
                    {
                        bestDist = d;
                        bestTarget = target;
                    }
                }

                if (bestTarget != null)
                {
                    ped.Task.Combat(bestTarget);
                }
            }
        }

        private void ToggleHoldPosition()
        {
            if (activeBodyguards.Count == 0)
            {
                Notify("~y~No bodyguards to command.");
                return;
            }
            holdPositionActive = !holdPositionActive;
            foreach (ActiveBodyguard bg in activeBodyguards)
            {
                if (bg.Ped == null || !bg.Ped.Exists() || bg.Ped.IsDead) continue;
                if (holdPositionActive)
                {
                    bg.Ped.Task.StandStill(-1);
                    Function.Call(Hash.SET_PED_KEEP_TASK, bg.Ped, true);
                }
                else
                {
                    bg.Ped.Task.ClearAll();
                    ApplyRulesOfEngagement(bg.Ped, false);
                }
            }

            if (holdPositionActive)
            {
                holdPositionItem.SetRightLabel("~g~ON");
                GTA.UI.Screen.ShowSubtitle("~y~Guards holding position.", 3000);
            }
            else
            {
                holdPositionItem.SetRightLabel("~r~OFF");
                GTA.UI.Screen.ShowSubtitle("~g~Guards released, resuming formation.", 3000);
            }
        }

        private void CancelAllTasks()
        {
            if (activeBodyguards.Count == 0)
            {
                Notify("~y~No active bodyguards.");
                return;
            }
            holdPositionActive = false;
            holdPositionItem.SetRightLabel("~r~OFF");
            foreach (ActiveBodyguard bg in activeBodyguards)
            {
                bg.AssignedVehicleHandle = 0;
                if (bg.Ped == null || !bg.Ped.Exists() || bg.Ped.IsDead) continue;
                bg.Ped.Task.ClearAllImmediately();
                ApplyRulesOfEngagement(bg.Ped, false);
            }
            GTA.UI.Screen.ShowSubtitle("~g~All guard tasks cleared.", 3000);
        }

        private void DismissAllGuards()
        {
            if (activeBodyguards.Count == 0)
            {
                Notify("~y~No bodyguards to dismiss.");
                return;
            }
            int count = activeBodyguards.Count;
            if (driveSession != null)
            {
                driveSession = null;
            }
            convoyActive = false;
            convoyModeItem.SetRightLabel("~r~OFF");
            holdPositionActive = false;
            holdPositionItem.SetRightLabel("~r~OFF");

            for (int i = activeBodyguards.Count - 1; i >= 0; i--)
            {
                ActiveBodyguard bg = activeBodyguards[i];
                if (bg.Blip != null && bg.Blip.Exists()) bg.Blip.Delete();
                if (bg.Ped != null && bg.Ped.Exists())
                {
                    Function.Call(Hash.REMOVE_PED_FROM_GROUP, bg.Ped);
                    bg.Ped.BlockPermanentEvents = false;
                    if (bg.Ped.IsInVehicle()) bg.Ped.Task.LeaveVehicle();
                    bg.Ped.Task.Wander();
                    bg.Ped.MarkAsNoLongerNeeded();
                }
            }
            activeBodyguards.Clear();
            GTA.UI.Screen.ShowSubtitle(string.Format("~g~Dismissed {0} bodyguard(s).", count), 3000);
        }

        private void InitiateDriveToWaypoint()
        {
            if (!Game.IsWaypointActive)
            {
                Notify("~r~No waypoint set. Open the map and place a waypoint first.");
                return;
            }
            if (activeBodyguards.Count == 0)
            {
                Notify("~r~No bodyguards available to drive.");
                return;
            }

            Ped driver = null;
            foreach (ActiveBodyguard bg in activeBodyguards)
            {
                if (bg.Ped != null && bg.Ped.Exists() && !bg.Ped.IsDead)
                {
                    driver = bg.Ped;
                    break;
                }
            }
            if (driver == null)
            {
                Notify("~r~No living bodyguard available to drive.");
                return;
            }

            Vehicle veh = FindDriveSessionVehicle();
            if (veh == null || !veh.Exists())
            {
                Notify("~r~No vehicle found nearby. Spawn one from Fleet Management or park one close.");
                return;
            }

            Vector3 wp = World.WaypointPosition;
            veh.LockStatus = VehicleLockStatus.Unlocked;
            driver.Task.ClearAll();
            driver.Task.EnterVehicle(veh, VehicleSeat.Driver, 15000, 2.0f, EnterVehicleFlags.None);

            int cap = veh.PassengerCapacity;
            VehicleSeat[] seats = { VehicleSeat.RightRear, VehicleSeat.LeftRear, VehicleSeat.Passenger };
            int sIdx = 0;
            foreach (ActiveBodyguard bg in activeBodyguards)
            {
                if (bg.Ped == driver || bg.Ped == null || !bg.Ped.Exists() || bg.Ped.IsDead) continue;
                while (sIdx < seats.Length && !veh.IsSeatFree(seats[sIdx])) sIdx++;
                if (sIdx < seats.Length && cap > 1)
                {
                    bg.Ped.Task.EnterVehicle(veh, seats[sIdx], 15000, 2.0f, EnterVehicleFlags.None);
                    sIdx++;
                }
            }

            driveSession = new DriveToWaypointSession
            {
                Driver = driver,
                SessionVehicle = veh,
                Destination = wp,
                CurrentPhase = DrivePhase.Boarding,
                BoardingDeadline = DateTime.UtcNow.AddSeconds(30),
                DepartDeadline = DateTime.MaxValue,
                DriveTaskNextApply = DateTime.MinValue,
                Hurrying = false,
                DriverStopped = false,
                DrivingTicks = 0
            };

            GTA.UI.Screen.ShowSubtitle("~y~Driver ready. Get in the vehicle - departing in 30 seconds.", 3500);
        }

        private Vehicle FindDriveSessionVehicle()
        {
            Ped player = Game.Player.Character;
            if (player.IsInVehicle() && player.CurrentVehicle.Exists()) return player.CurrentVehicle;

            Vehicle best = null;
            float bestDist = 60.0f;
            foreach (ActiveVehicle av in activeVehicles)
            {
                if (av.Vehicle != null && av.Vehicle.Exists() && !av.Vehicle.IsDead)
                {
                    float d = av.Vehicle.Position.DistanceTo(player.Position);
                    if (d < bestDist) { bestDist = d; best = av.Vehicle; }
                }
            }
            if (best != null) return best;

            foreach (Vehicle v in World.GetNearbyVehicles(player.Position, 35.0f))
            {
                if (v != null && v.Exists() && !v.IsDead)
                {
                    float d = v.Position.DistanceTo(player.Position);
                    if (d < bestDist) { bestDist = d; best = v; }
                }
            }
            return best;
        }

        private void ProcessDriveSession()
        {
            if (driveSession == null) return;
            if (driveSession.Driver == null || !driveSession.Driver.Exists() || driveSession.Driver.IsDead ||
                driveSession.SessionVehicle == null || !driveSession.SessionVehicle.Exists() || driveSession.SessionVehicle.IsDead)
            {
                Notify("~r~Drive session ended: driver or vehicle lost.");
                driveSession = null;
                return;
            }

            Ped player = Game.Player.Character;
            Vehicle veh = driveSession.SessionVehicle;

            if (driveSession.CurrentPhase == DrivePhase.Boarding)
            {
                if (player.IsInVehicle(veh))
                {
                    driveSession.CurrentPhase = DrivePhase.WaitingToDepart;
                    driveSession.DepartDeadline = DateTime.UtcNow.AddSeconds(5);
                    GTA.UI.Screen.ShowSubtitle("~g~Hold on letting everyone board. Departing in 5 seconds.", 3000);
                }
                else if (DateTime.UtcNow >= driveSession.BoardingDeadline)
                {
                    driveSession.CurrentPhase = DrivePhase.Driving;
                    driveSession.DriveTaskNextApply = DateTime.MinValue;
                }
            }
            else if (driveSession.CurrentPhase == DrivePhase.WaitingToDepart)
            {
                int rem = (int)Math.Ceiling((driveSession.DepartDeadline - DateTime.UtcNow).TotalSeconds);
                if (rem <= 0)
                {
                    driveSession.CurrentPhase = DrivePhase.Driving;
                    driveSession.DriveTaskNextApply = DateTime.MinValue;
                    GTA.UI.Screen.ShowSubtitle("~g~Driving to waypoint.", 3000);
                }
            }
            else if (driveSession.CurrentPhase == DrivePhase.Driving)
            {
                if (!driveSession.Driver.IsInVehicle(veh))
                {
                    driveSession.Driver.SetIntoVehicle(veh, VehicleSeat.Driver);
                }

                float dist2d = new Vector2(veh.Position.X - driveSession.Destination.X, veh.Position.Y - driveSession.Destination.Y).Length();
                if (dist2d < 22.0f)
                {
                    Function.Call(Hash.BRING_VEHICLE_TO_HALT, veh, 5.0f, 2, false);
                    driveSession = null;
                    GTA.UI.Screen.ShowSubtitle("~g~Destination reached.", 3500);
                    return;
                }

                if (!driveSession.DriverStopped && DateTime.UtcNow >= driveSession.DriveTaskNextApply)
                {
                    ApplyDriveTask();
                    driveSession.DriveTaskNextApply = DateTime.UtcNow.AddSeconds(3);
                }
            }
        }

        private void ApplyDriveTask()
        {
            if (driveSession == null || driveSession.Driver == null || driveSession.SessionVehicle == null) return;
            float speed = driveSession.Hurrying ? 38.0f : 20.0f;
            int style = driveSession.Hurrying ? 786468 : 786603;
            Vector3 d = driveSession.Destination;
            Function.Call(Hash.TASK_VEHICLE_DRIVE_TO_COORD_LONGRANGE,
                driveSession.Driver, driveSession.SessionVehicle, d.X, d.Y, d.Z, speed, style, 12.0f);
        }

        private void ApplyDriverMode()
        {
            if (driveSession == null)
            {
                Notify("~y~No active drive session.");
                return;
            }
            string sel = "Normal";
            try
            {
                object obj = driverModeItem.Items[driverModeItem.Index];
                if (obj != null) sel = obj.ToString();
            }
            catch { }

            if (sel == "Hurry")
            {
                driveSession.DriverStopped = false;
                driveSession.Hurrying = true;
                ApplyDriveTask();
                GTA.UI.Screen.ShowSubtitle("~r~Driver hurrying!", 2500);
            }
            else if (sel == "Stop")
            {
                driveSession.DriverStopped = true;
                Function.Call(Hash.BRING_VEHICLE_TO_HALT, driveSession.SessionVehicle, 5.0f, 3, false);
                GTA.UI.Screen.ShowSubtitle("~y~Driver stopping.", 2500);
            }
            else if (sel == "Resume" || sel == "Normal")
            {
                driveSession.DriverStopped = false;
                driveSession.Hurrying = false;
                ApplyDriveTask();
                GTA.UI.Screen.ShowSubtitle("~g~Driver at normal speed.", 2500);
            }
        }

        private void HandlePassengerBoardHold()
        {
            Ped player = Game.Player.Character;
            if (player.IsInVehicle())
            {
                holdEnterTicks = 0;
                return;
            }

            if (Game.IsKeyPressed(boardKey))
            {
                holdEnterTicks++;
                if (holdEnterTicks >= 20)
                {
                    int pct = Math.Min(100, ((holdEnterTicks - 20) * 100) / 25);
                    if (pct > 0 && pct < 100)
                    {
                        GTA.UI.Screen.ShowSubtitle("~y~Hold to board as passenger... " + pct + "%", 200);
                    }
                    if (holdEnterTicks >= 45)
                    {
                        holdEnterTicks = 0;
                        TryBoardNearestVehicleAsPassenger();
                    }
                }
            }
            else
            {
                holdEnterTicks = 0;
            }
        }

        private void TryBoardNearestVehicleAsPassenger()
        {
            Ped player = Game.Player.Character;
            Vehicle best = null;
            float bestDist = 8.0f;
            foreach (Vehicle v in World.GetNearbyVehicles(player.Position, 8.0f))
            {
                if (v == null || !v.Exists() || v.IsDead) continue;
                float d = v.Position.DistanceTo(player.Position);
                if (d < bestDist) { bestDist = d; best = v; }
            }
            if (best == null)
            {
                GTA.UI.Screen.ShowSubtitle("~r~No vehicle close enough. Walk up to the car first.", 2500);
                return;
            }

            VehicleSeat seat = GetFirstFreePassengerSeat(best);
            if (seat == VehicleSeat.None)
            {
                GTA.UI.Screen.ShowSubtitle("~r~No free passenger seat in that vehicle.", 2500);
                return;
            }

            best.LockStatus = VehicleLockStatus.Unlocked;
            player.Task.EnterVehicle(best, seat, 10000, 2.0f, EnterVehicleFlags.None);
            GTA.UI.Screen.ShowSubtitle("~g~Get in, your driver's got the wheel.", 2500);
        }

        private void BribeAuthorities()
        {
            try
            {
                int stars = Game.Player.Wanted.WantedLevel;
                if (stars <= 0)
                {
                    Notify("~y~You have no wanted level to clear.");
                    return;
                }
                int cost = (stars <= 2) ? 500 : (stars == 3 ? 2500 : 10000);
                if (Game.Player.Money < cost)
                {
                    Notify(string.Format("~r~Insufficient funds! Need ${0} to bribe ({1} star{2}).", cost, stars, stars == 1 ? "" : "s"));
                    return;
                }
                Game.Player.Money -= cost;
                Game.Player.Wanted.SetWantedLevel(0, false);
                Game.Player.Wanted.ApplyWantedLevelChangeNow(false);
                Function.Call(Hash.CLEAR_PLAYER_WANTED_LEVEL, Game.Player);
                GTA.UI.Screen.ShowSubtitle(string.Format("~g~Authorities bribed for ${0}. Wanted level cleared.", cost), 3500);
            }
            catch (Exception ex)
            {
                Notify("~r~Bribe error: " + ex.Message);
            }
        }

        private void ActivatePoliticalImmunity()
        {
            try
            {
                if (immunityActive && immunityEndTime > DateTime.UtcNow)
                {
                    int rem = (int)Math.Ceiling((immunityEndTime - DateTime.UtcNow).TotalSeconds);
                    Notify(string.Format("~y~Political Immunity already active ({0}s remaining).", rem));
                    return;
                }
                if (Game.Player.Money < 15000)
                {
                    Notify("~r~Insufficient funds! Need $15,000 for Political Immunity.");
                    return;
                }
                Game.Player.Money -= 15000;
                immunityActive = true;
                immunityEndTime = DateTime.UtcNow.AddMinutes(5);
                Game.Player.Wanted.SetWantedLevel(0, false);
                Game.Player.Wanted.ApplyWantedLevelChangeNow(false);
                GTA.UI.Screen.ShowSubtitle("~g~Political Immunity active - wanted level suppressed for 5 minutes.", 3500);
            }
            catch (Exception ex)
            {
                Notify("~r~Political Immunity error: " + ex.Message);
            }
        }

        private void ActivateMedicalCare()
        {
            try
            {
                if (medicalCareSession != null)
                {
                    Notify("~y~Medical team is already en route.");
                    return;
                }
                if (Game.Player.Money < medicalBaseCost)
                {
                    Notify("~r~Insufficient funds! Need at least $" + medicalBaseCost + " for Medical Care.");
                    return;
                }

                Ped player = Game.Player.Character;
                double a = rng.NextDouble() * Math.PI * 2.0;
                Vector3 streetPos = World.GetNextPositionOnStreet(player.Position + new Vector3((float)Math.Cos(a) * 140f, (float)Math.Sin(a) * 140f, 0f));
                if (streetPos == Vector3.Zero) streetPos = player.Position.Around(90f);

                Vehicle veh = World.CreateVehicle(new Model("landstalker2"), streetPos);
                if (veh == null || !veh.Exists()) veh = World.CreateVehicle(new Model(VehicleHash.Ambulance), streetPos);
                if (veh == null || !veh.Exists())
                {
                    Notify("~r~Medical team failed to deploy.");
                    return;
                }

                veh.Mods.WindowTint = VehicleWindowTint.PureBlack;
                Ped medic = World.CreatePed(new Model(PedHash.Doctor01SMM), streetPos + new Vector3(2f, 2f, 0f));
                if (medic == null || !medic.Exists())
                {
                    veh.Delete();
                    Notify("~r~Medical team failed to deploy.");
                    return;
                }
                medic.IsInvincible = true;
                medic.BlockPermanentEvents = true;
                medic.SetIntoVehicle(veh, VehicleSeat.Driver);

                Blip blip = veh.AddBlip();
                blip.Color = BlipColor.Green;
                blip.Scale = 0.7f;
                blip.Name = "Medical Team";

                medicalCareSession = new MedicalCareSession
                {
                    Medic = medic,
                    Vehicle = veh,
                    Blip = blip,
                    Phase = MedicalCarePhase.Approaching,
                    SlowTicks = 0,
                    NextDriveApply = DateTime.MinValue
                };

                GTA.UI.Screen.ShowSubtitle("~g~Medical team en route. Walk behind the vehicle to receive treatment.", 3500);
            }
            catch (Exception ex)
            {
                Notify("~r~Medical Care error: " + ex.Message);
            }
        }

        private void ProcessMedicalCare()
        {
            if (medicalCareSession == null) return;
            try
            {
                Vehicle veh = medicalCareSession.Vehicle;
                Ped medic = medicalCareSession.Medic;
                if (veh == null || !veh.Exists() || veh.IsDead || medic == null || !medic.Exists() || medic.IsDead)
                {
                    CleanupMedicalCare();
                    return;
                }

                Ped player = Game.Player.Character;
                if (medicalCareSession.Phase == MedicalCarePhase.Approaching)
                {
                    float d = veh.Position.DistanceTo(player.Position);
                    if (d <= 22.0f)
                    {
                        Function.Call(Hash.BRING_VEHICLE_TO_HALT, veh, 5.0f, 2, false);
                        medicalCareSession.Phase = MedicalCarePhase.Parked;
                        GTA.UI.Screen.ShowSubtitle("~g~Medical team arrived. Walk behind the vehicle to receive treatment.", 3500);
                        return;
                    }
                    if (DateTime.UtcNow >= medicalCareSession.NextDriveApply)
                    {
                        Function.Call(Hash.TASK_VEHICLE_DRIVE_TO_COORD_LONGRANGE,
                            medic, veh, player.Position.X, player.Position.Y, player.Position.Z, 28.0f, 786468, 12.0f);
                        medicalCareSession.NextDriveApply = DateTime.UtcNow.AddSeconds(3);
                    }
                }
                else
                {
                    Vector3 rear = veh.Position - veh.ForwardVector * 4.0f;
                    Function.Call(Hash.DRAW_MARKER, 1, rear.X, rear.Y, rear.Z - 1.0f,
                        0f, 0f, 0f, 0f, 0f, 0f, 2.0f, 2.0f, 1.0f, 0, 220, 100, 150, false, false, 2, false, null, null, false);

                    if (player.Position.DistanceTo(rear) <= 3.0f)
                    {
                        GTA.UI.Screen.ShowSubtitle(string.Format("~g~Press [{0}] to receive medical treatment.", healKey), 250);
                        if (Game.IsKeyPressed(healKey) && !healKeyWasPressed)
                        {
                            healKeyWasPressed = true;
                            PerformMedicalHealing();
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Notify("~r~Medical Care error: " + ex.Message);
                CleanupMedicalCare();
            }
        }

        private void PerformMedicalHealing()
        {
            try
            {
                Ped player = Game.Player.Character;
                int totalMissingPct = 0;
                if (player.MaxHealth > 0 && player.Health < player.MaxHealth)
                {
                    totalMissingPct += (int)Math.Ceiling(((player.MaxHealth - player.Health) * 100.0) / player.MaxHealth);
                }
                int healedGuards = 0;
                foreach (ActiveBodyguard bg in activeBodyguards)
                {
                    if (bg.Ped != null && bg.Ped.Exists() && !bg.Ped.IsDead)
                    {
                        healedGuards++;
                        if (bg.Ped.MaxHealth > 0 && bg.Ped.Health < bg.Ped.MaxHealth)
                        {
                            totalMissingPct += (int)Math.Ceiling(((bg.Ped.MaxHealth - bg.Ped.Health) * 100.0) / bg.Ped.MaxHealth);
                        }
                    }
                }

                int totalCost = medicalBaseCost + totalMissingPct * medicalPercentCost;
                if (Game.Player.Money < totalCost)
                {
                    Notify("~r~Insufficient funds! Treatment costs $" + totalCost + ".");
                    return;
                }

                player.Health = player.MaxHealth;
                player.Armor = 100;
                foreach (ActiveBodyguard bg in activeBodyguards)
                {
                    if (bg.Ped != null && bg.Ped.Exists() && !bg.Ped.IsDead)
                    {
                        bg.Ped.Health = bg.Ped.MaxHealth;
                        bg.Ped.Armor = 100;
                    }
                }

                Game.Player.Money -= totalCost;
                GTA.UI.Screen.ShowSubtitle(string.Format("~g~Treatment complete! Player + {0} guard(s) fully healed. Cost: ~w~${1}", healedGuards, totalCost), 3500);
                CleanupMedicalCare();
            }
            catch (Exception ex)
            {
                Notify("~r~Healing error: " + ex.Message);
            }
        }

        private void CleanupMedicalCare()
        {
            if (medicalCareSession == null) return;
            if (medicalCareSession.Blip != null && medicalCareSession.Blip.Exists()) medicalCareSession.Blip.Delete();
            if (medicalCareSession.Medic != null && medicalCareSession.Medic.Exists()) medicalCareSession.Medic.MarkAsNoLongerNeeded();
            if (medicalCareSession.Vehicle != null && medicalCareSession.Vehicle.Exists()) medicalCareSession.Vehicle.MarkAsNoLongerNeeded();
            medicalCareSession = null;
        }

        private void RefreshGuardManagementMenu()
        {
            guardManagementMenu.Clear();
            if (activeBodyguards.Count == 0)
            {
                guardManagementMenu.AddItem(new UIMenuItem("No active bodyguards", "Hire guards from the Recruitment Center."));
                guardManagementMenu.RefreshIndex();
                return;
            }

            for (int i = 0; i < activeBodyguards.Count; i++)
            {
                ActiveBodyguard bg = activeBodyguards[i];
                if (bg.Ped == null || !bg.Ped.Exists() || bg.Ped.IsDead) continue;

                int hpPct = (bg.Ped.MaxHealth > 0) ? Math.Max(0, Math.Min(100, (bg.Ped.Health * 100) / bg.Ped.MaxHealth)) : 100;
                string col = hpPct < 35 ? "~r~" : (hpPct < 70 ? "~y~" : "~g~");
                string wpn = bg.Ped.Weapons.Current != null ? bg.Ped.Weapons.Current.Hash.ToString() : "None";
                string task = GetGuardTaskDescription(bg.Ped);

                var item = new UIMenuItem(string.Format("Guard {0}", i + 1), string.Format("{0}{1}% HP ~w~| Weapon: {2} | Task: {3}", col, hpPct, wpn, task));
                item.SetRightLabel(col + hpPct + "% HP");
                guardManagementMenu.AddItem(item);
            }
            guardManagementMenu.RefreshIndex();
        }

        private string GetGuardTaskDescription(Ped ped)
        {
            if (holdPositionActive) return "Holding Position";
            if (driveSession != null && driveSession.Driver == ped) return "Driving to Waypoint";
            if (ped.IsInCombat) return "In Combat";
            if (ped.IsInVehicle()) return "In Vehicle (" + (convoyActive ? "Convoy" : "Escort") + ")";
            return currentROE.ToString();
        }

        private void HandleAssassination()
        {
            if (activeBodyguards.Count == 0 || pool.IsAnyMenuOpen()) return;

            bool pressed = Game.IsKeyPressed(assassinKey);
            if (pressed && !assassinKeyWasPressed)
            {
                assassinKeyWasPressed = true;
                try
                {
                    OutputArgument outEnt = new OutputArgument();
                    if (Function.Call<bool>(Hash.GET_ENTITY_PLAYER_IS_FREE_AIMING_AT, Game.Player, outEnt))
                    {
                        Entity ent = Entity.FromHandle(outEnt.GetResult<int>());
                        Ped target = ent as Ped;
                        if (target == null && ent is Vehicle)
                        {
                            Vehicle tv = (Vehicle)ent;
                            if (tv.Driver != null && tv.Driver.Exists()) target = tv.Driver;
                        }
                        if (target != null && target.Exists() && !target.IsDead && !IsFriendlyPed(target, Game.Player.Character))
                        {
                            int count = 0;
                            foreach (ActiveBodyguard bg in activeBodyguards)
                            {
                                if (bg.Ped != null && bg.Ped.Exists() && !bg.Ped.IsDead)
                                {
                                    if (IsGuardDrivingAssignedVehicle(bg.Ped)) continue;
                                    bg.Ped.Task.Combat(target);
                                    count++;
                                }
                            }
                            if (count > 0)
                            {
                                GTA.UI.Screen.ShowSubtitle(string.Format("~r~{0} guard{1}: Neutralizing target!", count, count == 1 ? "" : "s"), 2500);
                            }
                        }
                    }
                }
                catch (Exception ex)
                {
                    Notify("~r~Assassination error: " + ex.Message);
                }
            }
            else if (!pressed)
            {
                assassinKeyWasPressed = false;
            }
        }

        private void HandleGuardIdleAnimations()
        {
            if (activeBodyguards.Count == 0) return;
            Ped player = Game.Player.Character;
            if (player.Velocity.LengthSquared() < 0.1f && !player.IsInVehicle() && !player.IsInCombat)
            {
                if (playerIdleStart == DateTime.MaxValue) playerIdleStart = DateTime.UtcNow;
            }
            else
            {
                playerIdleStart = DateTime.MaxValue;
                return;
            }

            if ((DateTime.UtcNow - playerIdleStart).TotalSeconds < 6.0) return;

            foreach (ActiveBodyguard bg in activeBodyguards)
            {
                Ped ped = bg.Ped;
                if (ped == null || !ped.Exists() || ped.IsDead || ped.IsInVehicle() || ped.IsInCombat) continue;
                if (holdPositionActive) continue;
                if (DateTime.UtcNow < bg.NextIdleAnimTime) continue;

                var pair = BodyguardIdleAnims[rng.Next(BodyguardIdleAnims.Length)];
                Function.Call(Hash.REQUEST_ANIM_DICT, pair.Item1);
                if (Function.Call<bool>(Hash.HAS_ANIM_DICT_LOADED, pair.Item1))
                {
                    ped.Task.PlayAnimation(pair.Item1, pair.Item2, 4.0f, -4.0f, 5000, AnimationFlags.Loop, 0f);
                    bg.NextIdleAnimTime = DateTime.UtcNow.AddSeconds(rng.Next(12, 24));
                    bg.IdleAnimEndTime = DateTime.UtcNow.AddSeconds(5);
                }
            }
        }

        private void OnTick(object sender, EventArgs e)
        {
            pool.ProcessMenus();

            bool keyDown = Game.IsKeyPressed(menuKey);
            bool padCombo = Function.Call<bool>(Hash.IS_DISABLED_CONTROL_PRESSED, 0, 206) &&
                            Function.Call<bool>(Hash.IS_DISABLED_CONTROL_JUST_PRESSED, 0, 173);

            if ((keyDown && !menuKeyWasPressed) || padCombo)
            {
                menuKeyWasPressed = true;
                if (pool.IsAnyMenuOpen()) pool.CloseAllMenus();
                else mainMenu.Visible = true;
            }
            else if (!keyDown)
            {
                menuKeyWasPressed = false;
            }

            if (immunityActive)
            {
                if (DateTime.UtcNow >= immunityEndTime)
                {
                    immunityActive = false;
                    Notify("~y~Political Immunity has expired.");
                }
                else if (Game.Player.Wanted.WantedLevel > 0)
                {
                    Game.Player.Wanted.SetWantedLevel(0, false);
                    Game.Player.Wanted.ApplyWantedLevelChangeNow(false);
                    Function.Call(Hash.CLEAR_PLAYER_WANTED_LEVEL, Game.Player);
                }
            }

            if (!Game.IsKeyPressed(healKey)) healKeyWasPressed = false;

            ProcessMedicalCare();
            HandleAssassination();
            HandleGuardIdleAnimations();
            ProcessDeliveriesAndAirSupport();
            ProcessDriveSession();
            HandlePassengerBoardHold();
            CheckBodyguardStatusAndCombat();
            ProcessConvoyMode();
        }

        private void OnAborted(object sender, EventArgs e)
        {
            for (int i = activeBodyguards.Count - 1; i >= 0; i--)
            {
                ActiveBodyguard bg = activeBodyguards[i];
                if (bg.Blip != null && bg.Blip.Exists()) bg.Blip.Delete();
                if (bg.Ped != null && bg.Ped.Exists()) bg.Ped.Delete();
            }
            activeBodyguards.Clear();

            for (int i = activeVehicles.Count - 1; i >= 0; i--)
            {
                ActiveVehicle av = activeVehicles[i];
                if (av.Blip != null && av.Blip.Exists()) av.Blip.Delete();
            }
            activeVehicles.Clear();

            for (int i = groundDeliveries.Count - 1; i >= 0; i--)
            {
                CleanupGroundDelivery(groundDeliveries[i]);
                if (groundDeliveries[i].Vehicle != null && groundDeliveries[i].Vehicle.Exists())
                    groundDeliveries[i].Vehicle.Delete();
            }
            groundDeliveries.Clear();

            DismissAllAirSupport();
            CleanupMedicalCare();
        }
    }
}
