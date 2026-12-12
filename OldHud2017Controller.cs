using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using GameData;
using Player;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GTFO_2017OldHUD
{
    /// <summary>
    /// Ultra-minimal IL2CPP MonoBehaviour shell (ZERO nested types, ZERO custom/generic fields,
    /// ZERO ref/out methods) so ClassInjector.RegisterTypeInIl2Cpp & Il2CppInteropFix.Patcher
    /// can NEVER crash or conflict on any profile. All runtime state lives in OldHud2017Runtime.
    /// </summary>
    public class OldHud2017Controller : MonoBehaviour
    {
        public OldHud2017Controller(IntPtr ptr) : base(ptr) { }

        public static void EnsureInstance()
        {
            OldHud2017Runtime.EnsureInstance();
        }

        private void Awake()
        {
            OldHud2017Runtime.OnAwake(this);
        }

        private void Update()
        {
            OldHud2017Runtime.OnUpdate(this);
        }

        private void LateUpdate()
        {
            OldHud2017Runtime.OnLateUpdate();
        }
    }

    internal struct LiveSentryInfo
    {
        public SentryGunInstance Sg;
        public HudDataBridge.TrackedSentry Entry;
        public bool IsLocal;
        public float DistSq;
        public bool IsFiring;
        public bool HasTarget;
    }

    internal sealed class CachedMateInfo
    {
        public string RawName;
        public string TitleName;
        public string UpperName;
        public string ToolName;
        public float NextToolRefreshTime;
    }

    internal sealed class SquadCardUI
    {
        public GameObject Root;
        public Image EmptyBg;
        public Image HealthFill;
        public Image HelmetPortrait;
        public Image HelmetRedOverlay;
        public Image ColorPip;
        public TextMeshProUGUI HpTxt;
        public TextMeshProUGUI NameTxt;
        public TextMeshProUGUI ToolTxt;
        public int LastVariant = -1;
        public int LastHpPct = -1;
        public bool LastDowned;
        public int LastColorSlot = -1;
        public string LastHpStr = string.Empty;
        public string LastNameStr = string.Empty;
        public string LastToolStr = string.Empty;
    }

    internal sealed class NameplateUI
    {
        public GameObject Root;
        public RectTransform Rect;
        public TextMeshProUGUI NameTxt;
        public Image DotImg;
        public string LastName = string.Empty;
        public bool LastAlive = true;
        public float LastAlpha = -1f;
    }

    internal sealed class Sentry3DHoloUI
    {
        public GameObject Root;
        public RectTransform Rect;
        public CanvasGroup Group;
        public TextMeshProUGUI AmmoTxt;
        public TextMeshProUGUI ShadowTxt;
        public TextMeshProUGUI EchoTxt;
        public Image BarFillImg;
        public Image TetherImg;
        public readonly Image[] Brackets = new Image[8];
        public string LastAmmoStr = string.Empty;
        public int LastStatusState = -1;
        public float LastAmmoRel = -1f;
        public float LastAlpha = -1f;
    }

    internal sealed class FixedLoadoutSlotUI
    {
        public GameObject Root;
        public RectTransform RootRect;
        public CanvasGroup Group;
        public GameObject RibbonObj;
        public GameObject RedWedgeObj;
        public GameObject NameObj;
        public Image RibbonBg;
        public Image RedWedge;
        public Image IconImg;
        public TextMeshProUGUI AmmoTxt;
        public TextMeshProUGUI NameTxt;
        public float CurrentX;
        public float TargetX;
        public bool InitializedX;
        public bool LastActive;
        public bool LastEmpty;
        public bool LastLow;
        public string LastAmmoStr = string.Empty;
        public string LastNameStr = string.Empty;
        public uint LastItemId = uint.MaxValue;
        public string LastItemKey = string.Empty;
        public PUI_InventoryItem CachedVanillaSlotUI;
        public float NextNameRefreshTime;
    }

    /// <summary>
    /// Pure managed C# HUD runtime (NEVER injected into IL2CPP).
    /// Implements isolated Sub-Canvases, zero-GC buffers, zero FindObjectsOfType spam,
    /// and LateUpdate chat box lifting.
    /// </summary>
    internal sealed class OldHud2017Runtime
    {
        private const int VisorLayer = 31;
        private const int MaxWorldSentries = 8;

        private static OldHud2017Controller _controller;
        private static OldHud2017Runtime _rt;

        private Transform _hostTransform;
        private Camera _visorCam;
        private Camera _cachedWorldCam;
        private Canvas _canvas;
        private RectTransform _hudRoot;
        private TMP_FontAsset _font;

        // Subtle curved helmet-visor glass optics (own static sub-canvas)
        private Image _visorOpticsImg;

        // Subtle visor red hit flash (disabled when alpha == 0 for zero full-screen overdraw!)
        private GameObject _damageFlashObj;
        private Image _damageFlashImg;

        // Feature 1: 2017 Sleek Left-Aligned Interaction Prompt Bar (1:02 PLACE SENTRY GUN / HOLD 'E')
        private GameObject _interactPromptObj;
        private RectTransform _interactPromptRect;
        private TextMeshProUGUI _interactActionTxt;
        private Image _interactFillImg;
        private TextMeshProUGUI _interactKeyTxt;
        private string _lastInteractRaw = string.Empty;
        private string _lastInteractAction = string.Empty;
        private string _lastInteractKey = string.Empty;
        private int _lastInteractLen = -1;
        private int _lastInteractHash;
        private float _lastInteractFill = -1f;
        private bool _vanillaPromptHidden;

        // Feature 1: 2017 Thin 4-Tick Crosshair Reticle (+) & Crimson Diagonal X Hitmarker
        private GameObject _reticleRootObj;
        private RectTransform _retTickTop;
        private RectTransform _retTickBottom;
        private RectTransform _retTickLeft;
        private RectTransform _retTickRight;
        private float _lastReticleGap = -1f;
        private GameObject _hitmarkerObj;
        private RectTransform _hitmarkerRect;
        private Image _hitmarkerImg;

        // Feature 2: 2017 Minimal Floating Teammate Nameplates
        private readonly NameplateUI[] _nameplates = new NameplateUI[3];

        // Crisp Zero-Blur 3D Dual-Plane Holographic Sentry Displays (rendered via post-process-free 3D _visorCam, Pool of 8)
        private readonly Sentry3DHoloUI[] _sentryHoloPool = new Sentry3DHoloUI[MaxWorldSentries];

        // Top-Left: Warden Objective (own sub-canvas)
        private RectTransform _topLeftAnchor;
        private TextMeshProUGUI _objHeaderTxt;
        private TextMeshProUGUI _objBodyTxt;
        private string _lastObjHeaderTxt = string.Empty;
        private string _lastObjBodyTxt = string.Empty;
        private string _lastRawObjHeader = string.Empty;
        private string _lastRawObjBody = string.Empty;
        private string _cachedHighlightedBody = string.Empty;
        private int _lastObjDepthFt = -9999;

        // Top-Center: Two-Segment Glowing Health Bar & Backlit Red-Orange WARNING Lamp (own sub-canvas)
        private RectTransform _topCenterAnchor;
        private GameObject _warningBannerObj;
        private CanvasGroup _warningLitGroup;
        private TextMeshProUGUI _warningTxt;
        private float _warningPulseTimer;
        private RectTransform _healthLeftRect;
        private RectTransform _healthRightRect;
        private Image _healthLeftImg;
        private Image _healthRightImg;
        private Image _healthLeftGlow;
        private Image _healthRightGlow;
        private Image _healthRailImg;
        private float _lastLocalHpRel = -1f;
        private bool _lastLocalAlive = true;

        // Top-Right: Radial Compass (own sub-canvas) & Floating Sentry Status (own sub-canvas)
        private RectTransform _topRightAnchor;
        private RectTransform _compassRingRect;
        private Image _localCompassConeImg;
        private int _lastLocalColorSlot = -1;
        private readonly RectTransform[] _teammateConeRects = new RectTransform[3];
        private readonly Image[] _teammateConeImgs = new Image[3];
        private readonly int[] _lastMateColorSlots = { -1, -1, -1 };
        private GameObject _sentryPanelObj;
        private TextMeshProUGUI _sentryTitleTxt;
        private TextMeshProUGUI _sentryStatusTxt;
        private TextMeshProUGUI _sentryAmmoTxt;
        private string _lastSentryTitleTxt = string.Empty;
        private string _lastSentryStatusTxt = string.Empty;
        private string _lastSentryAmmoTxt = string.Empty;

        // Bottom-Left: 3 Squad Diamond Cards (own sub-canvas)
        private RectTransform _bottomLeftAnchor;
        private readonly SquadCardUI[] _squadCards = new SquadCardUI[3];

        // Bottom-Right: Fixed-Order Parallel Diagonal Loadout Row (own sub-canvas)
        private RectTransform _bottomRightAnchor;
        private readonly FixedLoadoutSlotUI[] _fixedLoadoutSlots = new FixedLoadoutSlotUI[5];
        private static readonly InventorySlot[] FixedSlotOrder =
        {
            InventorySlot.GearStandard,
            InventorySlot.GearSpecial,
            InventorySlot.GearClass,
            InventorySlot.ResourcePack,
            InventorySlot.Consumable
        };

        // Chat box reposition & vanilla teammate marker suppression (applied cleanly in LateUpdate AFTER GTFO updates!)
        private bool _wantChatLift;
        private PUI_GameEventLog _cachedEventLog;
        private IntPtr _savedChatLogPtr = IntPtr.Zero;
        private Vector2 _savedChatOrigPos;
        private bool _loggedChatLift;
        private readonly NavMarker[] _cachedTeammateMarkers = new NavMarker[3];

        // Cached state flags & staggered timers
        private bool _vanillaHidden;
        private bool _vanillaCrosshairHidden;
        private bool _suppressedVanillaMarkers;
        private bool _hudBuilt;

        private float _healthTimer;
        private float _ammoTimer;
        private float _squadTimer;
        private float _objectiveTimer;
        private float _interactPromptTimer;
        private float _vanillaCheckTimer;
        private int _lastDeployedClassCount;
        private float _nextSentryReconcileTime;
        private bool _anyLoadoutSliding;

        // Feature 2: Loadout Row Auto-Fade state (2017 trailer 0:46 -> 1:12 behavior)
        private InventorySlot _lastTrackedWieldedSlot = InventorySlot.None;
        private int _lastOwnedSlotMask = -1;
        private float _loadoutRevealTimer;

        // Feature 5: Camera turn lag + weapon fire / hit helmet inertia spring
        private bool _hasLastCamAngles;
        private float _lastCamYaw;
        private float _lastCamPitch;
        private float _lastObservedKick;
        private float _lastObservedDamageAlpha;
        private Vector2 _inertiaOffset;

        // Reusable zero-GC buffers
        private readonly List<LiveSentryInfo> _liveSentriesBuf = new List<LiveSentryInfo>(8);
        private readonly List<IntPtr> _deadSentryKeysBuf = new List<IntPtr>(8);
        private readonly List<int> _visibleSlotsBuf = new List<int>(5);
        private readonly Dictionary<IntPtr, CachedMateInfo> _mateCache = new Dictionary<IntPtr, CachedMateInfo>(4);
        private static readonly StringBuilder _sbShared = new StringBuilder(160);

        private static readonly Regex AmberHighlightRegex = new Regex(
            @"(ZONE[_\s]?\d+[A-Z]?|Zone\s+\d+[A-Z]?|(?:HSU|CELL|KEY|BULKHEAD|POWER|TERMINAL|SEC_DOOR|DOOR|TURBINE|MATTER|CRYO)_[A-Z0-9_]+|\b[A-Z]\d{2}[A-Z]\b)",
            RegexOptions.Compiled);

        private static readonly Regex BotPrefixRegex = new Regex(
            @"^(\s*[\[\(【]\s*(?:BOT|機器人|机器人|AI)\s*[\]\)】]\s*)+",
            RegexOptions.Compiled | RegexOptions.IgnoreCase);

        private static readonly Regex MultiSpaceRegex = new Regex(
            @"\s{2,}",
            RegexOptions.Compiled);

        // Exact 1080p-sampled 2017 GTFO Trailer Palette
        private static readonly Color ColHudWhite = new Color(0.90f, 0.94f, 0.96f, 0.94f);
        private static readonly Color ColHudSoft = new Color(0.80f, 0.85f, 0.88f, 0.82f);
        private static readonly Color ColHudTool = new Color(0.76f, 0.82f, 0.86f, 0.68f);
        private static readonly Color ColCompassRed = new Color(0.86f, 0.40f, 0.34f, 0.96f);
        private static readonly Color ColDiamondFull = new Color(0.58f, 0.64f, 0.69f, 0.72f);
        private static readonly Color ColDiamondDamagedEmpty = new Color(0.24f, 0.08f, 0.06f, 0.78f);
        private static readonly Color ColDiamondDowned = new Color(0.56f, 0.06f, 0.06f, 0.88f);
        private static readonly Color ColWarningRed = new Color(0.96f, 0.20f, 0.14f, 0.98f);
        private static readonly Color ColWarningLitText = new Color(0.36f, 0.04f, 0.02f, 0.96f);

        private static readonly Color[] SlotVisorColors =
        {
            new Color(0.42f, 0.68f, 0.94f, 0.88f),
            new Color(0.92f, 0.50f, 0.24f, 0.88f),
            new Color(0.36f, 0.82f, 0.58f, 0.88f),
            new Color(0.86f, 0.40f, 0.62f, 0.88f)
        };

        public static void EnsureInstance()
        {
            if (_controller != null && !_controller.WasCollected) return;
            var go = new GameObject("GTFO_2017OldHUD_Root");
            UnityEngine.Object.DontDestroyOnLoad(go);
            go.hideFlags = HideFlags.HideAndDontSave;
            _controller = go.AddComponent<OldHud2017Controller>();
        }

        public static void OnAwake(OldHud2017Controller host)
        {
            ProceduralSprites.EnsureInitialized();
            _rt = new OldHud2017Runtime { _hostTransform = host.transform };
        }

        public static void OnUpdate(OldHud2017Controller host)
        {
            if (_rt == null)
                _rt = new OldHud2017Runtime { _hostTransform = host.transform };
            _rt.Tick();
        }

        public static void OnLateUpdate()
        {
            if (_rt == null) return;
            _rt.ApplyChatBoxLiftLate();
            _rt.EnforceHideVanillaTeammateMarkersLate();
        }

        private void TryAcquireFont()
        {
            if (_font != null) return;
            try
            {
                var pl = GuiManager.Current?.m_playerLayer;
                if (pl?.m_wardenObjective?.m_header?.font != null)
                {
                    _font = pl.m_wardenObjective.m_header.font;
                    return;
                }
                if (pl?.m_playerStatus?.m_healthText?.font != null)
                {
                    _font = pl.m_playerStatus.m_healthText.font;
                    return;
                }
                if (TMP_Settings.defaultFontAsset != null)
                {
                    _font = TMP_Settings.defaultFontAsset;
                }
            }
            catch { }
        }

        private static void AddSubCanvas(GameObject go, bool needsTexCoord1 = true)
        {
            var sub = go.AddComponent<Canvas>();
            sub.overrideSorting = false;
            sub.additionalShaderChannels = needsTexCoord1
                ? AdditionalCanvasShaderChannels.TexCoord1
                : AdditionalCanvasShaderChannels.None;
        }

        private void BuildHud()
        {
            if (_hudBuilt) return;
            TryAcquireFont();
            if (_font == null) return;

            _hudBuilt = true;

            // ForgeFrameGen-safe Forward non-MSAA 3D Perspective Visor Camera on isolated Layer 31
            var camObj = new GameObject("OldHUD2017_VisorCam");
            camObj.transform.SetParent(_hostTransform, false);
            camObj.transform.position = new Vector3(0f, 0f, -500f);
            camObj.layer = VisorLayer;
            _visorCam = camObj.AddComponent<Camera>();
            _visorCam.clearFlags = CameraClearFlags.Depth;
            _visorCam.cullingMask = 1 << VisorLayer;
            _visorCam.orthographic = false;
            _visorCam.fieldOfView = 52f;
            _visorCam.nearClipPlane = 0.1f;
            _visorCam.farClipPlane = 100f;
            _visorCam.depth = 50f;
            _visorCam.renderingPath = RenderingPath.Forward;
            _visorCam.allowHDR = false;
            _visorCam.allowMSAA = false;
            _visorCam.useOcclusionCulling = false;

            var canvasObj = new GameObject("OldHUD2017_Canvas");
            canvasObj.transform.SetParent(_hostTransform, false);
            canvasObj.layer = VisorLayer;
            _canvas = canvasObj.AddComponent<Canvas>();
            _canvas.planeDistance = 12f;
            _canvas.sortingOrder = 55;
            _canvas.additionalShaderChannels = AdditionalCanvasShaderChannels.TexCoord1;

            var scaler = canvasObj.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            // Feature 5: Subtle Curved Helmet-Visor Corner Vignette (own static sub-canvas — builds ONCE!)
            var opticsObj = CreateUIObject("VisorOptics", canvasObj.transform);
            StretchFull(opticsObj);
            AddSubCanvas(opticsObj, false);
            _visorOpticsImg = opticsObj.AddComponent<Image>();
            _visorOpticsImg.sprite = ProceduralSprites.VisorOptics;
            _visorOpticsImg.raycastTarget = false;
            ApplyVisorOpticsConfig();

            // Subtle visor damage flash (disabled when idle -> ZERO full-screen overdraw!)
            _damageFlashObj = CreateUIObject("DamageFlash", canvasObj.transform);
            StretchFull(_damageFlashObj);
            AddSubCanvas(_damageFlashObj, false);
            _damageFlashImg = _damageFlashObj.AddComponent<Image>();
            _damageFlashImg.sprite = ProceduralSprites.SolidWhite;
            _damageFlashImg.color = new Color(0.85f, 0.08f, 0.06f, 0f);
            _damageFlashImg.raycastTarget = false;
            _damageFlashObj.SetActive(false);

            // Isolated Dynamic Overlay Sub-Canvas (only lightweight moving world markers + reticle)
            var dynamicOverlayObj = CreateUIObject("DynamicOverlay", canvasObj.transform);
            StretchFull(dynamicOverlayObj);
            AddSubCanvas(dynamicOverlayObj, true);

            BuildTeammateNameplates(dynamicOverlayObj.transform);
            BuildSentryHoloPool(dynamicOverlayObj.transform);
            BuildCenterCrosshairAndHitmarker(dynamicOverlayObj.transform);

            // Feature 1: 2017 Sleek Left-Aligned Interaction Prompt Bar (own isolated Sub-Canvas!)
            Build2017InteractPrompt(canvasObj.transform);

            // Main swayable HUD root — NO CanvasGroup on parent so nested Sub-Canvases stay 100% isolated & zero-lag!
            var rootObj = CreateUIObject("HUD_Root", canvasObj.transform);
            _hudRoot = rootObj.GetComponent<RectTransform>();
            StretchFull(rootObj);

            BuildTopLeftObjective(_hudRoot);
            BuildTopCenterVitals(_hudRoot);
            BuildTopRightCompassAndSentry(_hudRoot);
            BuildBottomLeftSquad(_hudRoot);
            BuildBottomRightAmmo(_hudRoot);

            SetLayerRecursive(canvasObj, VisorLayer);
            ApplyRenderModeAndCurvature();

            Plugin.Logger.LogInfo("GTFO 2017HUD v1.0.2 (Zero-Blur 3D Dual-Plane Sentry Holograms + Localized Status + Full 2017 Prototype HUD) built successfully.");
        }

        // =====================================================================
        // FEATURE 1: 2017 THIN CROSSHAIR RETICLE (+) & CRIMSON X HITMARKER
        // =====================================================================
        private void BuildCenterCrosshairAndHitmarker(Transform parent)
        {
            _reticleRootObj = CreateUIObject("Reticle2017", parent);
            var rRect = _reticleRootObj.GetComponent<RectTransform>();
            rRect.anchorMin = new Vector2(0.5f, 0.5f);
            rRect.anchorMax = new Vector2(0.5f, 0.5f);
            rRect.sizeDelta = new Vector2(64f, 64f);
            rRect.anchoredPosition = Vector2.zero;

            _retTickTop = CreateReticleTick("TickTop", rRect, 90f, new Vector2(0f, 11f));
            _retTickBottom = CreateReticleTick("TickBottom", rRect, 90f, new Vector2(0f, -11f));
            _retTickLeft = CreateReticleTick("TickLeft", rRect, 0f, new Vector2(-11f, 0f));
            _retTickRight = CreateReticleTick("TickRight", rRect, 0f, new Vector2(11f, 0f));
            _lastReticleGap = 11f;

            _hitmarkerObj = CreateUIObject("Hitmarker2017", parent);
            _hitmarkerRect = _hitmarkerObj.GetComponent<RectTransform>();
            _hitmarkerRect.anchorMin = new Vector2(0.5f, 0.5f);
            _hitmarkerRect.anchorMax = new Vector2(0.5f, 0.5f);
            _hitmarkerRect.sizeDelta = new Vector2(44f, 44f);
            _hitmarkerRect.anchoredPosition = Vector2.zero;
            _hitmarkerImg = _hitmarkerObj.AddComponent<Image>();
            _hitmarkerImg.sprite = ProceduralSprites.HitmarkerX;
            _hitmarkerImg.color = Color.clear;
            _hitmarkerImg.raycastTarget = false;
            _hitmarkerObj.SetActive(false);
        }

        private RectTransform CreateReticleTick(string name, Transform parent, float rotZ, Vector2 pos)
        {
            var go = CreateUIObject(name, parent);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(11f, 3.2f);
            rt.anchoredPosition = pos;
            rt.localEulerAngles = new Vector3(0f, 0f, rotZ);
            var img = go.AddComponent<Image>();
            img.sprite = ProceduralSprites.ReticleTick;
            img.color = new Color(0.88f, 0.96f, 1f, 0.88f);
            img.raycastTarget = false;
            return rt;
        }

        // =====================================================================
        // FEATURE 1 (v3.0): 2017 SLEEK LEFT-ALIGNED INTERACTION PROMPT BAR
        // Exact 1:02 trailer look: "PLACE SENTRY GUN" above translucent
        // scanline steel-slate bar with "HOLD 'E'" + smooth hold fill!
        // =====================================================================
        private void Build2017InteractPrompt(Transform parent)
        {
            _interactPromptObj = CreateUIObject("InteractPrompt2017", parent);
            AddSubCanvas(_interactPromptObj, true);
            _interactPromptRect = _interactPromptObj.GetComponent<RectTransform>();
            _interactPromptRect.anchorMin = new Vector2(0.5f, 0.5f);
            _interactPromptRect.anchorMax = new Vector2(0.5f, 0.5f);
            _interactPromptRect.pivot = new Vector2(0.5f, 0.5f);
            _interactPromptRect.anchoredPosition = new Vector2(0f, -212f);
            _interactPromptRect.sizeDelta = new Vector2(310f, 54f);

            // Top warm ivory-amber action label ("PLACE SENTRY GUN")
            _interactActionTxt = CreateTMP("ActionLabel", _interactPromptRect, "PLACE SENTRY GUN", 19f, FontStyles.Normal, TextAlignmentOptions.BottomLeft, new Color(0.96f, 0.91f, 0.78f, 0.96f));
            _interactActionTxt.characterSpacing = 1.4f;
            var aR = _interactActionTxt.rectTransform;
            aR.anchorMin = new Vector2(0f, 0f);
            aR.anchorMax = new Vector2(1f, 1f);
            aR.offsetMin = new Vector2(2f, 28f);
            aR.offsetMax = new Vector2(0f, 0f);
            aR.localScale = new Vector3(1.06f, 1f, 1f);
            _lastInteractAction = _interactActionTxt.text;

            // Bottom steel-slate scanline bar ("HOLD 'E'")
            var barObj = CreateUIObject("PromptBar", _interactPromptRect);
            var barR = barObj.GetComponent<RectTransform>();
            barR.anchorMin = new Vector2(0f, 0f);
            barR.anchorMax = new Vector2(1f, 0f);
            barR.pivot = new Vector2(0.5f, 0f);
            barR.anchoredPosition = Vector2.zero;
            barR.sizeDelta = new Vector2(0f, 25f);
            var barBg = barObj.AddComponent<Image>();
            barBg.sprite = ProceduralSprites.PromptBarBg;
            barBg.color = Color.white;
            barBg.raycastTarget = false;

            // Smooth left-to-right hold progress sweep inside the bar
            var fillObj = CreateUIObject("PromptHoldFill", barR);
            StretchFull(fillObj);
            _interactFillImg = fillObj.AddComponent<Image>();
            _interactFillImg.sprite = ProceduralSprites.SolidWhite;
            _interactFillImg.type = Image.Type.Filled;
            _interactFillImg.fillMethod = Image.FillMethod.Horizontal;
            _interactFillImg.fillOrigin = (int)Image.OriginHorizontal.Left;
            _interactFillImg.fillAmount = 0f;
            _interactFillImg.color = new Color(0.84f, 0.93f, 1f, 0.48f);
            _interactFillImg.raycastTarget = false;

            // Crisp bold white key label ("HOLD 'E'") flush-left inside the bar
            _interactKeyTxt = CreateTMP("KeyLabel", barR, "HOLD 'E'", 17f, FontStyles.Bold, TextAlignmentOptions.MidlineLeft, new Color(0.96f, 0.98f, 1f, 0.98f));
            _interactKeyTxt.characterSpacing = 1.6f;
            var kR = _interactKeyTxt.rectTransform;
            StretchFull(kR.gameObject);
            kR.offsetMin = new Vector2(7f, 0f);
            kR.offsetMax = new Vector2(-6f, 0f);
            kR.localScale = new Vector3(1.06f, 1f, 1f);
            _lastInteractKey = _interactKeyTxt.text;

            _interactPromptObj.SetActive(false);
        }

        // =====================================================================
        // FEATURE 2: 2017 MINIMAL FLOATING TEAMMATE NAMEPLATES (NAME + DOT)
        // =====================================================================
        private void BuildTeammateNameplates(Transform parent)
        {
            for (int i = 0; i < 3; i++)
            {
                var go = CreateUIObject($"Nameplate2017_{i}", parent);
                var rt = go.GetComponent<RectTransform>();
                rt.anchorMin = new Vector2(0.5f, 0.5f);
                rt.anchorMax = new Vector2(0.5f, 0.5f);
                rt.pivot = new Vector2(0.5f, 0f);
                rt.sizeDelta = new Vector2(180f, 38f);

                var nameTxt = CreateTMP("Name", rt, "Woods", 19f, FontStyles.Normal, TextAlignmentOptions.Center, new Color(0.92f, 0.96f, 0.98f, 0.88f));
                nameTxt.characterSpacing = 1.0f;
                var nRt = nameTxt.rectTransform;
                nRt.anchorMin = new Vector2(0f, 0.35f);
                nRt.anchorMax = new Vector2(1f, 1f);
                nRt.offsetMin = Vector2.zero;
                nRt.offsetMax = Vector2.zero;

                var dotObj = CreateUIObject("Dot", rt);
                var dRt = dotObj.GetComponent<RectTransform>();
                dRt.anchorMin = new Vector2(0.5f, 0f);
                dRt.anchorMax = new Vector2(0.5f, 0f);
                dRt.anchoredPosition = new Vector2(0f, 6f);
                dRt.sizeDelta = new Vector2(10f, 10f);
                var dotImg = dotObj.AddComponent<Image>();
                dotImg.sprite = ProceduralSprites.NameplateDot;
                dotImg.color = new Color(0.95f, 0.98f, 1f, 0.92f);
                dotImg.raycastTarget = false;

                go.SetActive(false);
                _nameplates[i] = new NameplateUI
                {
                    Root = go,
                    Rect = rt,
                    NameTxt = nameTxt,
                    DotImg = dotImg,
                    LastName = "Woods"
                };
            }
        }

        // =====================================================================
        // ZERO-BLUR 3D DUAL-PLANE HOLOGRAPHIC SENTRY DISPLAYS (POOL OF 8)
        // Rendered via post-process-free 3D _visorCam -> 100% immune to GTFO
        // Motion Blur, TAA ghosting, FrameGen smear & HDR bloom while keeping
        // true 3D perspective tilt, dual-plane Z parallax & wall occlusion!
        // =====================================================================
        private void BuildSentryHoloPool(Transform parent)
        {
            for (int i = 0; i < MaxWorldSentries; i++)
            {
                var go = CreateUIObject($"Sentry3DHolo_{i}", parent);
                var rt = go.GetComponent<RectTransform>();
                rt.anchorMin = new Vector2(0.5f, 0.5f);
                rt.anchorMax = new Vector2(0.5f, 0.5f);
                rt.pivot = new Vector2(0.5f, 0.5f);
                rt.sizeDelta = new Vector2(150f, 74f);

                var cg = go.AddComponent<CanvasGroup>();
                cg.alpha = 1f;
                cg.interactable = false;
                cg.blocksRaycasts = false;

                var ui = new Sentry3DHoloUI
                {
                    Root = go,
                    Rect = rt,
                    Group = cg,
                    LastAmmoStr = "350"
                };

                // 1) REAR 3D DEPTH PLANE (z = +26 UI units behind -> true 3D perspective parallax in _visorCam!)
                var rearPlane = CreateUIObject("RearDepthPlane", rt);
                StretchFull(rearPlane);
                var rearRt = rearPlane.GetComponent<RectTransform>();
                rearRt.localPosition = new Vector3(0f, 0f, 26f);

                var echoTxt = CreateTMP("AmmoEcho3D", rearRt, "350", 46f, FontStyles.Normal, TextAlignmentOptions.Center, new Color(0.50f, 0.82f, 1.0f, 0.24f));
                echoTxt.characterSpacing = 6.5f;
                var echoRt = echoTxt.rectTransform;
                echoRt.anchorMin = new Vector2(0f, 0.22f);
                echoRt.anchorMax = new Vector2(1f, 1f);
                echoRt.offsetMin = Vector2.zero;
                echoRt.offsetMax = Vector2.zero;
                echoRt.localScale = new Vector3(1.10f, 1f, 1f);
                ui.EchoTxt = echoTxt;

                // Delicate razor-thin 3D tactical corner brackets (ZERO solid box / ZERO PowerPoint frame!)
                Color brCol = new Color(0.80f, 0.92f, 0.98f, 0.42f);
                ui.Brackets[0] = CreateWorldLine(rearRt, "TL_H", new Vector2(-54f, 29f), new Vector2(12f, 1.6f), brCol);
                ui.Brackets[1] = CreateWorldLine(rearRt, "TL_V", new Vector2(-59f, 24f), new Vector2(1.6f, 12f), brCol);
                ui.Brackets[2] = CreateWorldLine(rearRt, "TR_H", new Vector2(54f, 29f), new Vector2(12f, 1.6f), brCol);
                ui.Brackets[3] = CreateWorldLine(rearRt, "TR_V", new Vector2(59f, 24f), new Vector2(1.6f, 12f), brCol);
                ui.Brackets[4] = CreateWorldLine(rearRt, "BL_H", new Vector2(-54f, -15f), new Vector2(12f, 1.6f), brCol);
                ui.Brackets[5] = CreateWorldLine(rearRt, "BL_V", new Vector2(-59f, -10f), new Vector2(1.6f, 12f), brCol);
                ui.Brackets[6] = CreateWorldLine(rearRt, "BR_H", new Vector2(54f, -15f), new Vector2(12f, 1.6f), brCol);
                ui.Brackets[7] = CreateWorldLine(rearRt, "BR_V", new Vector2(59f, -10f), new Vector2(1.6f, 12f), brCol);

                // 2) MID 3D DEPTH PLANE (z = +10 UI units): razor-thin live ammo bar + downward tether tick
                var midPlane = CreateUIObject("MidDepthPlane", rt);
                StretchFull(midPlane);
                var midRt = midPlane.GetComponent<RectTransform>();
                midRt.localPosition = new Vector3(0f, 0f, 10f);

                CreateWorldLine(midRt, "AmmoTrack", new Vector2(0f, -18f), new Vector2(96f, 2.4f), new Color(0.82f, 0.90f, 0.96f, 0.22f));
                var fillObj = CreateUIObject("AmmoFill", midRt);
                var fillRt = fillObj.GetComponent<RectTransform>();
                fillRt.anchorMin = new Vector2(0.5f, 0.5f);
                fillRt.anchorMax = new Vector2(0.5f, 0.5f);
                fillRt.anchoredPosition = new Vector2(0f, -18f);
                fillRt.sizeDelta = new Vector2(96f, 2.4f);
                var fillImg = fillObj.AddComponent<Image>();
                fillImg.sprite = ProceduralSprites.SolidWhite;
                fillImg.type = Image.Type.Filled;
                fillImg.fillMethod = Image.FillMethod.Horizontal;
                fillImg.fillOrigin = (int)Image.OriginHorizontal.Left;
                fillImg.fillAmount = 1f;
                fillImg.color = new Color(0.92f, 0.90f, 0.36f, 0.90f);
                fillImg.raycastTarget = false;
                ui.BarFillImg = fillImg;

                ui.TetherImg = CreateWorldLine(midRt, "TetherTick", new Vector2(0f, -28f), new Vector2(1.8f, 12f), new Color(0.84f, 0.94f, 1.0f, 0.44f));

                // 3) FRONT CRISP 2017 LED PLANE (z = 0): crisp shadow (z = +3) + razor-sharp pure white 2017 digits
                var shadowTxt = CreateTMP("AmmoShadow3D", rt, "350", 46f, FontStyles.Normal, TextAlignmentOptions.Center, new Color(0.01f, 0.015f, 0.02f, 0.80f));
                shadowTxt.characterSpacing = 6.5f;
                var shRt = shadowTxt.rectTransform;
                shRt.anchorMin = new Vector2(0f, 0.22f);
                shRt.anchorMax = new Vector2(1f, 1f);
                shRt.offsetMin = new Vector2(1.8f, -1.8f);
                shRt.offsetMax = new Vector2(1.8f, -1.8f);
                shRt.localPosition = new Vector3(shRt.localPosition.x, shRt.localPosition.y, 3f);
                shRt.localScale = new Vector3(1.10f, 1f, 1f);
                ui.ShadowTxt = shadowTxt;

                var txt = CreateTMP("AmmoFront3D", rt, "350", 46f, FontStyles.Normal, TextAlignmentOptions.Center, new Color(0.95f, 0.99f, 1.0f, 0.98f));
                txt.characterSpacing = 6.5f;
                var tRt = txt.rectTransform;
                tRt.anchorMin = new Vector2(0f, 0.22f);
                tRt.anchorMax = new Vector2(1f, 1f);
                tRt.offsetMin = Vector2.zero;
                tRt.offsetMax = Vector2.zero;
                tRt.localScale = new Vector3(1.10f, 1f, 1f);
                ui.AmmoTxt = txt;

                go.SetActive(false);
                _sentryHoloPool[i] = ui;
            }
        }

        private static Image CreateWorldLine(RectTransform parent, string name, Vector2 pos, Vector2 size, Color col)
        {
            var obj = CreateUIObject(name, parent);
            var rt = obj.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            var img = obj.AddComponent<Image>();
            img.sprite = ProceduralSprites.SolidWhite;
            img.color = col;
            img.raycastTarget = false;
            return img;
        }

        private void ApplyVisorOpticsConfig()
        {
            if (_visorOpticsImg == null) return;
            bool on = Plugin.CfgEnableVisorOptics.Value;
            _visorOpticsImg.gameObject.SetActive(on);
            if (on)
            {
                float alpha = Mathf.Clamp01(Plugin.CfgVisorOpticsIntensity.Value);
                _visorOpticsImg.color = new Color(1f, 1f, 1f, alpha);
            }
        }

        // =====================================================================
        // 1. TOP-LEFT: WARDEN OBJECTIVE (ISOLATED SUB-CANVAS)
        // =====================================================================
        private void BuildTopLeftObjective(Transform parent)
        {
            var anchor = CreateUIObject("TopLeft_Objective", parent);
            AddSubCanvas(anchor, true);
            _topLeftAnchor = anchor.GetComponent<RectTransform>();
            _topLeftAnchor.anchorMin = new Vector2(0f, 1f);
            _topLeftAnchor.anchorMax = new Vector2(0f, 1f);
            _topLeftAnchor.pivot = new Vector2(0f, 1f);
            _topLeftAnchor.anchoredPosition = new Vector2(28f, -34f);
            _topLeftAnchor.sizeDelta = new Vector2(440f, 115f);

            var headerObj = CreateUIObject("HeaderScanline", _topLeftAnchor);
            var hRect = headerObj.GetComponent<RectTransform>();
            hRect.anchorMin = new Vector2(0f, 1f);
            hRect.anchorMax = new Vector2(1f, 1f);
            hRect.pivot = new Vector2(0f, 1f);
            hRect.anchoredPosition = Vector2.zero;
            hRect.sizeDelta = new Vector2(0f, 28f);
            var hImg = headerObj.AddComponent<Image>();
            hImg.sprite = ProceduralSprites.ObjHeaderScanline;
            hImg.color = Color.white;
            hImg.raycastTarget = false;

            _objHeaderTxt = CreateTMP("HeaderText", hRect, "> 2523 FT - WARDEN OBJECTIVE", 17.5f, FontStyles.Bold, TextAlignmentOptions.MidlineLeft, ColHudWhite);
            _objHeaderTxt.characterSpacing = 2.0f;
            var htRect = _objHeaderTxt.rectTransform;
            StretchFull(htRect.gameObject);
            htRect.offsetMin = new Vector2(8f, 0f);
            htRect.offsetMax = new Vector2(-10f, 0f);
            htRect.localScale = new Vector3(1.06f, 1f, 1f);
            _lastObjHeaderTxt = _objHeaderTxt.text;

            _objBodyTxt = CreateTMP("BodyText", _topLeftAnchor, "> Explore the Complex", 15.5f, FontStyles.Normal, TextAlignmentOptions.TopLeft, new Color(0.86f, 0.90f, 0.94f, 0.88f));
            _objBodyTxt.enableWordWrapping = true;
            _objBodyTxt.richText = true;
            _objBodyTxt.characterSpacing = 1.0f;
            var btRect = _objBodyTxt.rectTransform;
            btRect.anchorMin = new Vector2(0f, 1f);
            btRect.anchorMax = new Vector2(1f, 1f);
            btRect.pivot = new Vector2(0f, 1f);
            btRect.anchoredPosition = new Vector2(36f, -35f);
            btRect.sizeDelta = new Vector2(-36f, 76f);
            btRect.localScale = new Vector3(1.04f, 1f, 1f);
            _lastObjBodyTxt = _objBodyTxt.text;
        }

        // =====================================================================
        // 2. TOP-CENTER: TWO-SEGMENT GLOWING HEALTH BAR + WARNING (SUB-CANVAS)
        // =====================================================================
        private void BuildTopCenterVitals(Transform parent)
        {
            var anchor = CreateUIObject("TopCenter_Vitals", parent);
            AddSubCanvas(anchor, true);
            _topCenterAnchor = anchor.GetComponent<RectTransform>();
            _topCenterAnchor.anchorMin = new Vector2(0.5f, 1f);
            _topCenterAnchor.anchorMax = new Vector2(0.5f, 1f);
            _topCenterAnchor.pivot = new Vector2(0.5f, 1f);
            _topCenterAnchor.anchoredPosition = new Vector2(0f, -80f);
            _topCenterAnchor.sizeDelta = new Vector2(680f, 76f);

            _warningBannerObj = CreateUIObject("WarningBanner", _topCenterAnchor);
            var wRect = _warningBannerObj.GetComponent<RectTransform>();
            wRect.anchorMin = new Vector2(0.5f, 1f);
            wRect.anchorMax = new Vector2(0.5f, 1f);
            wRect.pivot = new Vector2(0.5f, 1f);
            wRect.anchoredPosition = new Vector2(0f, 0f);
            wRect.sizeDelta = new Vector2(214f, 52f);

            // Dark smoked OFF-state capsule (1:19 look)
            var wImg = _warningBannerObj.AddComponent<Image>();
            wImg.sprite = ProceduralSprites.WarningFrame;
            wImg.color = Color.white;
            wImg.raycastTarget = false;

            // Backlit incandescent red-orange ON-state lamp + big warm bloom halo (1:23 look!)
            var litObj = CreateUIObject("WarningLitOverlay", wRect);
            var litRect = litObj.GetComponent<RectTransform>();
            litRect.anchorMin = new Vector2(0.5f, 0.5f);
            litRect.anchorMax = new Vector2(0.5f, 0.5f);
            litRect.pivot = new Vector2(0.5f, 0.5f);
            litRect.anchoredPosition = Vector2.zero;
            litRect.sizeDelta = new Vector2(242f, 80f);
            _warningLitGroup = litObj.AddComponent<CanvasGroup>();
            _warningLitGroup.alpha = 0f;
            _warningLitGroup.interactable = false;
            _warningLitGroup.blocksRaycasts = false;
            var litImg = litObj.AddComponent<Image>();
            litImg.sprite = ProceduralSprites.WarningFrameLit;
            litImg.color = Color.white;
            litImg.raycastTarget = false;

            _warningTxt = CreateTMP("WarningText", wRect, "WARNING", 19f, FontStyles.Bold, TextAlignmentOptions.Center, ColWarningRed);
            _warningTxt.characterSpacing = 5f;
            _warningTxt.rectTransform.localScale = new Vector3(1.18f, 1f, 1f);
            StretchFull(_warningTxt.gameObject);
            _warningBannerObj.SetActive(false);

            var railObj = CreateUIObject("HealthRail", _topCenterAnchor);
            var railRect = railObj.GetComponent<RectTransform>();
            railRect.anchorMin = new Vector2(0.5f, 0f);
            railRect.anchorMax = new Vector2(0.5f, 0f);
            railRect.pivot = new Vector2(0.5f, 0.5f);
            railRect.anchoredPosition = new Vector2(0f, 10f);
            railRect.sizeDelta = new Vector2(660f, 1.5f);
            _healthRailImg = railObj.AddComponent<Image>();
            _healthRailImg.sprite = ProceduralSprites.HealthGlow;
            _healthRailImg.color = new Color(0.84f, 0.90f, 0.94f, 0.24f);
            _healthRailImg.raycastTarget = false;

            var leftObj = CreateUIObject("HealthLeft", _topCenterAnchor);
            _healthLeftRect = leftObj.GetComponent<RectTransform>();
            _healthLeftRect.anchorMin = new Vector2(0.5f, 0f);
            _healthLeftRect.anchorMax = new Vector2(0.5f, 0f);
            _healthLeftRect.pivot = new Vector2(1f, 0.5f);
            _healthLeftRect.anchoredPosition = new Vector2(-3.5f, 10f);
            _healthLeftRect.sizeDelta = new Vector2(305f, 4f);

            _healthLeftGlow = CreateBarGlow(_healthLeftRect);
            _healthLeftImg = leftObj.AddComponent<Image>();
            _healthLeftImg.sprite = ProceduralSprites.SolidWhite;
            _healthLeftImg.color = new Color(0.95f, 0.98f, 1f, 0.96f);
            _healthLeftImg.raycastTarget = false;

            var rightObj = CreateUIObject("HealthRight", _topCenterAnchor);
            _healthRightRect = rightObj.GetComponent<RectTransform>();
            _healthRightRect.anchorMin = new Vector2(0.5f, 0f);
            _healthRightRect.anchorMax = new Vector2(0.5f, 0f);
            _healthRightRect.pivot = new Vector2(0f, 0.5f);
            _healthRightRect.anchoredPosition = new Vector2(3.5f, 10f);
            _healthRightRect.sizeDelta = new Vector2(305f, 4f);

            _healthRightGlow = CreateBarGlow(_healthRightRect);
            _healthRightImg = rightObj.AddComponent<Image>();
            _healthRightImg.sprite = ProceduralSprites.SolidWhite;
            _healthRightImg.color = new Color(0.95f, 0.98f, 1f, 0.96f);
            _healthRightImg.raycastTarget = false;
        }

        private Image CreateBarGlow(RectTransform barRect)
        {
            var glowObj = CreateUIObject("Glow", barRect);
            var gRect = glowObj.GetComponent<RectTransform>();
            gRect.anchorMin = Vector2.zero;
            gRect.anchorMax = Vector2.one;
            gRect.offsetMin = new Vector2(-8f, -6f);
            gRect.offsetMax = new Vector2(8f, 6f);
            var img = glowObj.AddComponent<Image>();
            img.sprite = ProceduralSprites.HealthGlow;
            img.color = new Color(0.75f, 0.90f, 0.98f, 0.55f);
            img.raycastTarget = false;
            return img;
        }

        // =====================================================================
        // 3. TOP-RIGHT: RADIAL COMPASS + SENTRY GUN STATUS (SPLIT SUB-CANVASES)
        // =====================================================================
        private void BuildTopRightCompassAndSentry(Transform parent)
        {
            var anchor = CreateUIObject("TopRight_CompassSentry", parent);
            _topRightAnchor = anchor.GetComponent<RectTransform>();
            _topRightAnchor.anchorMin = new Vector2(1f, 1f);
            _topRightAnchor.anchorMax = new Vector2(1f, 1f);
            _topRightAnchor.pivot = new Vector2(1f, 1f);
            _topRightAnchor.anchoredPosition = new Vector2(-48f, -44f);
            _topRightAnchor.sizeDelta = new Vector2(310f, 380f);

            var compassObj = CreateUIObject("CompassShell", _topRightAnchor);
            AddSubCanvas(compassObj, true);
            var cRect = compassObj.GetComponent<RectTransform>();
            cRect.anchorMin = new Vector2(1f, 1f);
            cRect.anchorMax = new Vector2(1f, 1f);
            cRect.pivot = new Vector2(1f, 1f);
            cRect.anchoredPosition = new Vector2(-24f, -8f);
            cRect.sizeDelta = new Vector2(174f, 174f);

            var bgImg = compassObj.AddComponent<Image>();
            bgImg.sprite = ProceduralSprites.CompassBgShadow;
            bgImg.color = Color.white;
            bgImg.raycastTarget = false;

            for (int i = 0; i < 3; i++)
            {
                var mateConeObj = CreateUIObject($"TeammateCone_{i}", cRect);
                var mcRect = mateConeObj.GetComponent<RectTransform>();
                mcRect.anchorMin = new Vector2(0.5f, 0.5f);
                mcRect.anchorMax = new Vector2(0.5f, 0.5f);
                mcRect.sizeDelta = new Vector2(96f, 96f);
                var mcImg = mateConeObj.AddComponent<Image>();
                mcImg.sprite = ProceduralSprites.CompassPieCone;
                mcImg.color = SlotVisorColors[(i + 1) % 4];
                mcImg.raycastTarget = false;
                mateConeObj.SetActive(false);

                _teammateConeRects[i] = mcRect;
                _teammateConeImgs[i] = mcImg;
            }

            var localConeObj = CreateUIObject("LocalPlayerCone", cRect);
            var lcRect = localConeObj.GetComponent<RectTransform>();
            lcRect.anchorMin = new Vector2(0.5f, 0.5f);
            lcRect.anchorMax = new Vector2(0.5f, 0.5f);
            lcRect.sizeDelta = new Vector2(102f, 102f);
            _localCompassConeImg = localConeObj.AddComponent<Image>();
            _localCompassConeImg.sprite = ProceduralSprites.CompassPieCone;
            _localCompassConeImg.color = SlotVisorColors[0];
            _localCompassConeImg.raycastTarget = false;

            var ringObj = CreateUIObject("CompassRing", cRect);
            _compassRingRect = ringObj.GetComponent<RectTransform>();
            StretchFull(ringObj);

            string[] dirs = { "N", "E", "S", "W" };
            Vector2[] pos =
            {
                new Vector2(0f, 76f),
                new Vector2(76f, 0f),
                new Vector2(0f, -76f),
                new Vector2(-76f, 0f)
            };
            float[] radialZ = { 0f, -90f, 180f, 90f };

            for (int i = 0; i < 4; i++)
            {
                var lbl = CreateTMP($"Dir_{dirs[i]}", _compassRingRect, dirs[i], 17f, FontStyles.Bold, TextAlignmentOptions.Center,
                    i == 0 ? ColCompassRed : ColHudWhite);
                var lr = lbl.rectTransform;
                lr.anchorMin = new Vector2(0.5f, 0.5f);
                lr.anchorMax = new Vector2(0.5f, 0.5f);
                lr.sizeDelta = new Vector2(26f, 26f);
                lr.anchoredPosition = pos[i];
                lr.localEulerAngles = new Vector3(0f, 0f, radialZ[i]);
                lr.localScale = new Vector3(1.15f, 1f, 1f);
            }

            _sentryPanelObj = CreateUIObject("SentryStatusPanel", _topRightAnchor);
            AddSubCanvas(_sentryPanelObj, true);
            var sRect = _sentryPanelObj.GetComponent<RectTransform>();
            sRect.anchorMin = new Vector2(1f, 1f);
            sRect.anchorMax = new Vector2(1f, 1f);
            sRect.pivot = new Vector2(1f, 1f);
            sRect.anchoredPosition = new Vector2(0f, -260f);
            sRect.sizeDelta = new Vector2(328f, 88f);

            // Authentic 2017 1:06-1:09 subtle dark smoked glass panel behind SENTRY GUN STATUS
            var sBg = _sentryPanelObj.AddComponent<Image>();
            sBg.sprite = ProceduralSprites.SolidWhite;
            sBg.color = new Color(0.04f, 0.06f, 0.08f, 0.40f);
            sBg.raycastTarget = false;

            _sentryTitleTxt = CreateTMP("SentryTitle", sRect, "SENTRY GUN STATUS", 17f, FontStyles.Normal, TextAlignmentOptions.Right, ColHudSoft);
            _sentryTitleTxt.characterSpacing = 1.8f;
            _sentryTitleTxt.rectTransform.anchorMin = new Vector2(0f, 1f);
            _sentryTitleTxt.rectTransform.anchorMax = new Vector2(1f, 1f);
            _sentryTitleTxt.rectTransform.pivot = new Vector2(1f, 1f);
            _sentryTitleTxt.rectTransform.anchoredPosition = new Vector2(-12f, -6f);
            _sentryTitleTxt.rectTransform.sizeDelta = new Vector2(-16f, 24f);
            _sentryTitleTxt.rectTransform.localScale = new Vector3(1.08f, 1f, 1f);
            _lastSentryTitleTxt = _sentryTitleTxt.text;

            _sentryStatusTxt = CreateTMP("SentryStatus", sRect, "STATUS: <color=#EBE034>Scanning for target</color>", 16f, FontStyles.Normal, TextAlignmentOptions.Right, ColHudSoft);
            _sentryStatusTxt.richText = true;
            _sentryStatusTxt.characterSpacing = 1.2f;
            _sentryStatusTxt.rectTransform.anchorMin = new Vector2(0f, 1f);
            _sentryStatusTxt.rectTransform.anchorMax = new Vector2(1f, 1f);
            _sentryStatusTxt.rectTransform.pivot = new Vector2(1f, 1f);
            _sentryStatusTxt.rectTransform.anchoredPosition = new Vector2(-12f, -31f);
            _sentryStatusTxt.rectTransform.sizeDelta = new Vector2(-16f, 24f);
            _sentryStatusTxt.rectTransform.localScale = new Vector3(1.08f, 1f, 1f);
            _lastSentryStatusTxt = _sentryStatusTxt.text;

            _sentryAmmoTxt = CreateTMP("SentryAmmo", sRect, "AMMUNITION: 350", 16f, FontStyles.Normal, TextAlignmentOptions.Right, ColHudSoft);
            _sentryAmmoTxt.characterSpacing = 1.2f;
            _sentryAmmoTxt.rectTransform.anchorMin = new Vector2(0f, 1f);
            _sentryAmmoTxt.rectTransform.anchorMax = new Vector2(1f, 1f);
            _sentryAmmoTxt.rectTransform.pivot = new Vector2(1f, 1f);
            _sentryAmmoTxt.rectTransform.anchoredPosition = new Vector2(-12f, -56f);
            _sentryAmmoTxt.rectTransform.sizeDelta = new Vector2(-16f, 24f);
            _sentryAmmoTxt.rectTransform.localScale = new Vector3(1.08f, 1f, 1f);
            _lastSentryAmmoTxt = _sentryAmmoTxt.text;

            _sentryPanelObj.SetActive(false);
        }

        // =====================================================================
        // 4. BOTTOM-LEFT: 3 SQUAD DIAMOND CARDS (ISOLATED SUB-CANVAS)
        // =====================================================================
        private void BuildBottomLeftSquad(Transform parent)
        {
            var anchor = CreateUIObject("BottomLeft_Squad", parent);
            AddSubCanvas(anchor, true);
            _bottomLeftAnchor = anchor.GetComponent<RectTransform>();
            _bottomLeftAnchor.anchorMin = new Vector2(0f, 0f);
            _bottomLeftAnchor.anchorMax = new Vector2(0f, 0f);
            _bottomLeftAnchor.pivot = new Vector2(0f, 0f);
            _bottomLeftAnchor.anchoredPosition = new Vector2(36f, 24f);
            _bottomLeftAnchor.sizeDelta = new Vector2(540f, 175f);

            for (int i = 0; i < 3; i++)
            {
                _squadCards[i] = BuildSingleDiamondCard(_bottomLeftAnchor, i);
                _squadCards[i].Root.SetActive(false);
            }
        }

        private SquadCardUI BuildSingleDiamondCard(Transform parent, int index)
        {
            var ui = new SquadCardUI();
            var slotObj = CreateUIObject($"SquadDiamond_{index}", parent);
            ui.Root = slotObj;
            var slotRect = slotObj.GetComponent<RectTransform>();
            slotRect.anchorMin = new Vector2(0f, 0f);
            slotRect.anchorMax = new Vector2(0f, 0f);
            slotRect.pivot = new Vector2(0.5f, 0.5f);
            slotRect.anchoredPosition = new Vector2(72f + index * 164f, 76f);
            slotRect.sizeDelta = new Vector2(114f, 114f);

            var bgObj = CreateUIObject("DiamondEmptyBg", slotRect);
            StretchFull(bgObj);
            ui.EmptyBg = bgObj.AddComponent<Image>();
            ui.EmptyBg.sprite = ProceduralSprites.DiamondMask;
            ui.EmptyBg.color = ColDiamondDamagedEmpty;
            ui.EmptyBg.raycastTarget = false;

            var fillObj = CreateUIObject("DiamondHealthFill", slotRect);
            StretchFull(fillObj);
            ui.HealthFill = fillObj.AddComponent<Image>();
            ui.HealthFill.sprite = ProceduralSprites.DiamondMask;
            ui.HealthFill.type = Image.Type.Filled;
            ui.HealthFill.fillMethod = Image.FillMethod.Vertical;
            ui.HealthFill.fillOrigin = (int)Image.OriginVertical.Bottom;
            ui.HealthFill.fillAmount = 1f;
            ui.HealthFill.color = ColDiamondFull;
            ui.HealthFill.raycastTarget = false;

            var helmObj = CreateUIObject("HelmetPortrait", slotRect);
            var hRect = helmObj.GetComponent<RectTransform>();
            hRect.anchorMin = new Vector2(0.5f, 0.5f);
            hRect.anchorMax = new Vector2(0.5f, 0.5f);
            hRect.anchoredPosition = new Vector2(0f, 2f);
            hRect.sizeDelta = new Vector2(94f, 94f);
            ui.HelmetPortrait = helmObj.AddComponent<Image>();
            ui.HelmetPortrait.sprite = ProceduralSprites.HelmetPortraits[index % 3];
            ui.HelmetPortrait.color = Color.white;
            ui.HelmetPortrait.raycastTarget = false;

            // Feature 3: Top-down crimson blood-loss helmet tint overlay (exact 1:19 split helmet glow!)
            var helmRedObj = CreateUIObject("HelmetRedOverlay", slotRect);
            var hrRect = helmRedObj.GetComponent<RectTransform>();
            hrRect.anchorMin = new Vector2(0.5f, 0.5f);
            hrRect.anchorMax = new Vector2(0.5f, 0.5f);
            hrRect.anchoredPosition = new Vector2(0f, 2f);
            hrRect.sizeDelta = new Vector2(94f, 94f);
            ui.HelmetRedOverlay = helmRedObj.AddComponent<Image>();
            ui.HelmetRedOverlay.sprite = ProceduralSprites.HelmetPortraits[index % 3];
            ui.HelmetRedOverlay.type = Image.Type.Filled;
            ui.HelmetRedOverlay.fillMethod = Image.FillMethod.Vertical;
            ui.HelmetRedOverlay.fillOrigin = (int)Image.OriginVertical.Top;
            ui.HelmetRedOverlay.fillAmount = 0f;
            ui.HelmetRedOverlay.color = new Color(0.96f, 0.14f, 0.10f, 0.78f);
            ui.HelmetRedOverlay.raycastTarget = false;
            helmRedObj.SetActive(false);

            var pipObj = CreateUIObject("CompassColorPip", slotRect);
            var pipR = pipObj.GetComponent<RectTransform>();
            pipR.anchorMin = new Vector2(0.5f, 0.5f);
            pipR.anchorMax = new Vector2(0.5f, 0.5f);
            pipR.anchoredPosition = new Vector2(0f, -63f);
            pipR.sizeDelta = new Vector2(9f, 9f);
            ui.ColorPip = pipObj.AddComponent<Image>();
            ui.ColorPip.sprite = ProceduralSprites.DiamondMask;
            ui.ColorPip.color = SlotVisorColors[(index + 1) % 4];
            ui.ColorPip.raycastTarget = false;

            ui.HpTxt = CreateTMP("HpLabel", slotRect, "100<size=72%>%</size>", 19f, FontStyles.Bold, TextAlignmentOptions.Center, ColHudWhite);
            ui.HpTxt.richText = true;
            var hpR = ui.HpTxt.rectTransform;
            hpR.anchorMin = new Vector2(0.5f, 0.5f);
            hpR.anchorMax = new Vector2(0.5f, 0.5f);
            hpR.anchoredPosition = new Vector2(-38f, -38f);
            hpR.sizeDelta = new Vector2(86f, 26f);
            hpR.localEulerAngles = new Vector3(0f, 0f, -45f);
            hpR.localScale = new Vector3(1.10f, 1f, 1f);
            ui.LastHpStr = ui.HpTxt.text;

            ui.NameTxt = CreateTMP("NameLabel", slotRect, "BISHOP", 18f, FontStyles.Normal, TextAlignmentOptions.Left, ColHudSoft);
            ui.NameTxt.characterSpacing = 1.8f;
            var nmR = ui.NameTxt.rectTransform;
            nmR.anchorMin = new Vector2(0.5f, 0.5f);
            nmR.anchorMax = new Vector2(0.5f, 0.5f);
            nmR.pivot = new Vector2(0f, 0.5f);
            nmR.anchoredPosition = new Vector2(8f, -62f);
            nmR.sizeDelta = new Vector2(130f, 24f);
            nmR.localEulerAngles = new Vector3(0f, 0f, 45f);
            nmR.localScale = new Vector3(1.08f, 1f, 1f);
            ui.LastNameStr = ui.NameTxt.text;

            ui.ToolTxt = CreateTMP("ToolLabel", slotRect, "BIO TRACKER", 13f, FontStyles.Normal, TextAlignmentOptions.Left, ColHudTool);
            ui.ToolTxt.characterSpacing = 1.4f;
            var tlR = ui.ToolTxt.rectTransform;
            tlR.anchorMin = new Vector2(0.5f, 0.5f);
            tlR.anchorMax = new Vector2(0.5f, 0.5f);
            tlR.pivot = new Vector2(0f, 0.5f);
            tlR.anchoredPosition = new Vector2(44f, 26f);
            tlR.sizeDelta = new Vector2(170f, 20f);
            tlR.localEulerAngles = new Vector3(0f, 0f, 45f);
            tlR.localScale = new Vector3(1.06f, 1f, 1f);
            ui.LastToolStr = ui.ToolTxt.text;

            return ui;
        }

        // =====================================================================
        // 5. BOTTOM-RIGHT: HORIZONTAL SIDE-BY-SIDE EQUIPMENT ROW (SUB-CANVAS)
        // =====================================================================
        private void BuildBottomRightAmmo(Transform parent)
        {
            var anchor = CreateUIObject("BottomRight_Ammo", parent);
            AddSubCanvas(anchor, true);
            _bottomRightAnchor = anchor.GetComponent<RectTransform>();
            _bottomRightAnchor.anchorMin = new Vector2(1f, 0f);
            _bottomRightAnchor.anchorMax = new Vector2(1f, 0f);
            _bottomRightAnchor.pivot = new Vector2(1f, 0f);
            _bottomRightAnchor.anchoredPosition = new Vector2(-42f, 24f);
            _bottomRightAnchor.sizeDelta = new Vector2(640f, 175f);

            for (int i = 0; i < FixedSlotOrder.Length; i++)
            {
                _fixedLoadoutSlots[i] = BuildFixedLoadoutSlot(_bottomRightAnchor, i);
                _fixedLoadoutSlots[i].Root.SetActive(false);
            }
        }

        private FixedLoadoutSlotUI BuildFixedLoadoutSlot(Transform parent, int index)
        {
            var go = CreateUIObject($"FixedLoadoutTile_{index}", parent);
            var grp = go.AddComponent<CanvasGroup>();
            grp.alpha = 1f;
            grp.interactable = false;
            grp.blocksRaycasts = false;
            var rootR = go.GetComponent<RectTransform>();
            rootR.anchorMin = new Vector2(1f, 0f);
            rootR.anchorMax = new Vector2(1f, 0f);
            rootR.pivot = new Vector2(0.5f, 0.5f);
            rootR.anchoredPosition = new Vector2(-72f - index * 150f, 74f);
            rootR.sizeDelta = new Vector2(142f, 92f);
            rootR.localEulerAngles = new Vector3(0f, 0f, -45f);

            var ribbonObj = CreateUIObject("Ribbon", rootR);
            var ribR = ribbonObj.GetComponent<RectTransform>();
            ribR.anchorMin = new Vector2(0f, 0f);
            ribR.anchorMax = new Vector2(0f, 0f);
            ribR.pivot = new Vector2(0f, 0f);
            ribR.anchoredPosition = Vector2.zero;
            ribR.sizeDelta = new Vector2(142f, 26f);
            var ribImg = ribbonObj.AddComponent<Image>();
            ribImg.sprite = ProceduralSprites.SolidWhite;
            ribImg.color = new Color(0.46f, 0.50f, 0.53f, 0.44f);
            ribImg.raycastTarget = false;

            var wedgeObj = CreateUIObject("RedWedge", rootR);
            var wRect = wedgeObj.GetComponent<RectTransform>();
            wRect.anchorMin = new Vector2(0f, 0f);
            wRect.anchorMax = new Vector2(0f, 0f);
            wRect.pivot = new Vector2(0f, 0f);
            wRect.anchoredPosition = new Vector2(137f, -2f);
            wRect.sizeDelta = new Vector2(44f, 44f);
            wRect.localEulerAngles = new Vector3(0f, 0f, 45f);
            var wImg = wedgeObj.AddComponent<Image>();
            wImg.sprite = ProceduralSprites.AmmoRedWedge;
            wImg.color = Color.white;
            wImg.raycastTarget = false;

            var ammoTxt = CreateTMP("AmmoTxt", rootR, "40 / 210", 19f, FontStyles.Bold, TextAlignmentOptions.MidlineLeft, ColHudWhite);
            ammoTxt.richText = true;
            ammoTxt.characterSpacing = 1.4f;
            var aR = ammoTxt.rectTransform;
            aR.anchorMin = new Vector2(0f, 0f);
            aR.anchorMax = new Vector2(0f, 0f);
            aR.pivot = new Vector2(0f, 0f);
            aR.anchoredPosition = new Vector2(8f, 0f);
            aR.sizeDelta = new Vector2(132f, 26f);
            aR.localScale = new Vector3(1.06f, 1f, 1f);

            var iconObj = CreateUIObject("Icon", rootR);
            var icR = iconObj.GetComponent<RectTransform>();
            icR.anchorMin = new Vector2(0f, 0f);
            icR.anchorMax = new Vector2(0f, 0f);
            icR.pivot = new Vector2(0f, 0f);
            icR.anchoredPosition = new Vector2(20f, 32f);
            icR.sizeDelta = new Vector2(82f, 46f);
            var icImg = iconObj.AddComponent<Image>();
            var slot = FixedSlotOrder[index];
            icImg.sprite = (slot == InventorySlot.GearStandard) ? ProceduralSprites.AmmoIconPrimary : GetIconForSlot(slot);
            icImg.color = Color.white;
            icImg.raycastTarget = false;

            var nameTxt = CreateTMP("NameTxt", rootR, "", 10.5f, FontStyles.Normal, TextAlignmentOptions.Left, new Color(0.76f, 0.82f, 0.86f, 0.44f));
            nameTxt.characterSpacing = 1.0f;
            var nR = nameTxt.rectTransform;
            nR.anchorMin = new Vector2(0f, 0f);
            nR.anchorMax = new Vector2(0f, 0f);
            nR.pivot = new Vector2(0f, 0f);
            nR.anchoredPosition = new Vector2(16f, 76f);
            nR.sizeDelta = new Vector2(126f, 15f);

            return new FixedLoadoutSlotUI
            {
                Root = go,
                RootRect = rootR,
                Group = grp,
                RibbonObj = ribbonObj,
                RedWedgeObj = wedgeObj,
                NameObj = nameTxt.gameObject,
                RibbonBg = ribImg,
                RedWedge = wImg,
                IconImg = icImg,
                AmmoTxt = ammoTxt,
                NameTxt = nameTxt,
                LastAmmoStr = ammoTxt.text,
                LastActive = true
            };
        }

        private void ApplyRenderModeAndCurvature()
        {
            bool use3D = Plugin.CfgUse3DVisorCamera.Value && _visorCam != null;
            if (_canvas != null)
            {
                if (use3D)
                {
                    _canvas.renderMode = RenderMode.ScreenSpaceCamera;
                    _canvas.worldCamera = _visorCam;
                    _canvas.planeDistance = 12f;
                }
                else
                {
                    _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                    _canvas.worldCamera = null;
                }
            }

            float c = Mathf.Clamp(Plugin.CfgVisorCurvature.Value, 0f, 1.4f);
            if (use3D)
            {
                if (_topLeftAnchor != null)
                    _topLeftAnchor.localEulerAngles = new Vector3(-4f * c, 20f * c, -5.5f * c);
                if (_topRightAnchor != null)
                    _topRightAnchor.localEulerAngles = new Vector3(-4f * c, -20f * c, 5.0f * c);
                if (_bottomLeftAnchor != null)
                    _bottomLeftAnchor.localEulerAngles = new Vector3(6f * c, 22f * c, 6.0f * c);
                if (_bottomRightAnchor != null)
                    _bottomRightAnchor.localEulerAngles = new Vector3(6f * c, -22f * c, -5.2f * c);
            }
            else
            {
                if (_topLeftAnchor != null)
                    _topLeftAnchor.localEulerAngles = new Vector3(0f, 0f, -5.2f * c);
                if (_topRightAnchor != null)
                    _topRightAnchor.localEulerAngles = new Vector3(0f, 0f, 4.5f * c);
                if (_bottomLeftAnchor != null)
                    _bottomLeftAnchor.localEulerAngles = new Vector3(0f, 0f, 5.5f * c);
                if (_bottomRightAnchor != null)
                    _bottomRightAnchor.localEulerAngles = new Vector3(0f, 0f, -4.8f * c);
            }
        }

        // =====================================================================
        // MAIN PER-FRAME UPDATE LOOP (ZERO-GC, SUB-CANVAS ISOLATED)
        // =====================================================================
        private void Tick()
        {
            HandleHotkeys();

            if (!_hudBuilt)
            {
                BuildHud();
                if (!_hudBuilt) return;
            }

            bool inGameplay = IsGameplayFocusState();
            bool shouldShow = Plugin.CfgEnabled.Value && inGameplay && PlayerManager.HasLocalPlayerAgent();
            _wantChatLift = shouldShow;

            if (_canvas != null && _canvas.enabled != shouldShow)
                _canvas.enabled = shouldShow;
            if (_visorCam != null)
            {
                bool camOn = shouldShow && Plugin.CfgUse3DVisorCamera.Value;
                if (_visorCam.enabled != camOn)
                    _visorCam.enabled = camOn;
            }

            float dt = Time.unscaledDeltaTime;
            _vanillaCheckTimer += dt;
            bool wantHideVanilla = shouldShow && Plugin.CfgHideVanillaHud.Value;
            bool wantHideCrosshair = shouldShow && Plugin.CfgEnable2017Crosshair.Value;
            if (wantHideVanilla != _vanillaHidden || wantHideCrosshair != _vanillaCrosshairHidden || _vanillaCheckTimer >= 1.0f)
            {
                _vanillaCheckTimer = 0f;
                UpdateVanillaHudVisibility(wantHideVanilla);
                UpdateVanillaCrosshairVisibility(wantHideCrosshair);
            }

            if (!shouldShow)
            {
                if (_suppressedVanillaMarkers)
                {
                    RestoreVanillaTeammateMarkers();
                    _suppressedVanillaMarkers = false;
                }
                if (_vanillaPromptHidden)
                {
                    RestoreVanillaInteractPrompt();
                }
                if (_interactPromptObj != null && _interactPromptObj.activeSelf)
                    _interactPromptObj.SetActive(false);
                HideAllWorldSentryHolos();
                _cachedWorldCam = null;
                _hasLastCamAngles = false;
                return;
            }

            try
            {
                var localPlayer = PlayerManager.GetLocalPlayerAgent();
                if (localPlayer == null) return;

                Camera worldCam = GetWorldCameraCached(localPlayer);

                UpdateCompassAndSquadCones(localPlayer);
                UpdateHelmetSway(localPlayer, dt);
                UpdateDamageFlash(dt);
                UpdateWarningPulse(dt);
                UpdateCrosshairAndHitmarker(dt);
                UpdateTeammateNameplates(localPlayer, worldCam);
                UpdateAllSentries(localPlayer, worldCam, dt);

                // Throttle 2017 Interaction Prompt to 20 Hz (cuts 8,800+ IL2CPP char marshaling calls/sec!)
                _interactPromptTimer += dt;
                if (_interactPromptTimer >= 0.05f)
                {
                    _interactPromptTimer = 0f;
                    Update2017InteractPrompt();
                }

                if (_loadoutRevealTimer > 0f)
                {
                    _loadoutRevealTimer = Mathf.Max(0f, _loadoutRevealTimer - dt);
                    if (_loadoutRevealTimer <= 0.56f)
                        UpdateLoadoutFadeAlpha();
                }

                if (_anyLoadoutSliding)
                    UpdateLoadoutSlideAnimation(dt);

                _ammoTimer += dt;
                if (_ammoTimer >= 0.07f)
                {
                    _ammoTimer = 0f;
                    UpdateAmmoModule(localPlayer);
                }

                _healthTimer += dt;
                if (_healthTimer >= 0.09f)
                {
                    _healthTimer = 0f;
                    UpdateLocalHealth(localPlayer);
                }

                _squadTimer += dt;
                if (_squadTimer >= 0.18f)
                {
                    _squadTimer = 0f;
                    UpdateSquadCards(localPlayer);
                }

                _objectiveTimer += dt;
                if (_objectiveTimer >= 0.50f)
                {
                    _objectiveTimer = 0f;
                    UpdateObjectivePanel(localPlayer);
                }
            }
            catch { }
        }

        /// <summary>
        /// Runs in LateUpdate AFTER PUI_GameEventLog.Update()/UpdateHeightOffset() every frame
        /// with ZERO Harmony patches on PUI_GameEventLog. Places the chat box cleanly at
        /// bottom-center (between the 3 squad diamonds and bottom-right loadout row) with zero overlap!
        /// </summary>
        private void ApplyChatBoxLiftLate()
        {
            try
            {
                if (_cachedEventLog == null || _cachedEventLog.WasCollected)
                    _cachedEventLog = GuiManager.Current?.m_playerLayer?.m_gameEventLog;

                var log = _cachedEventLog;
                if (log == null || !log.m_isSetup) return;

                IntPtr ptr = log.Pointer;
                if (_savedChatLogPtr != ptr)
                {
                    _savedChatLogPtr = ptr;
                    Vector2 curInit = log.GetPosition();
                    float origY = log.m_isYOffsetted ? log.m_originalYOffset : curInit.y;
                    _savedChatOrigPos = new Vector2(curInit.x, origY);
                    _loggedChatLift = false;
                }

                float lineH = Mathf.Abs(log.m_logItemHeight);
                if (lineH < 0.0001f) lineH = 20f;
                float eps = Mathf.Max(0.0005f, lineH * 0.02f);

                bool vanillaWantsOffset = PlayerChatManager.Current != null && PlayerChatManager.Current.WantsChatHeightOffset;
                Vector2 pos = log.GetPosition();

                if (_wantChatLift)
                {
                    Vector2 targetPos;
                    if (Plugin.CfgChatBottomCenter.Value)
                    {
                        float targetX = _savedChatOrigPos.x + 660f + Plugin.CfgChatCenterOffsetX.Value;
                        try
                        {
                            var rt = log.RectTrans;
                            if (rt != null)
                            {
                                var parentRt = rt.parent?.TryCast<RectTransform>();
                                float parentW = (parentRt != null && parentRt.rect.width > 400f) ? parentRt.rect.width : 1920f;
                                if (rt.anchorMin.x < 0.25f)
                                    targetX = (parentW - 560f) * 0.5f + Plugin.CfgChatCenterOffsetX.Value;
                                else if (rt.anchorMin.x <= 0.75f)
                                    targetX = -280f + Plugin.CfgChatCenterOffsetX.Value;
                            }
                        }
                        catch { }

                        float targetY = _savedChatOrigPos.y + Plugin.CfgChatCenterOffsetY.Value;
                        if (vanillaWantsOffset)
                            targetY = Mathf.Max(pos.y, targetY);
                        targetPos = new Vector2(targetX, targetY);
                    }
                    else
                    {
                        float lines = Mathf.Max(0f, Plugin.CfgChatOffsetLines.Value);
                        float targetY = lines > 0.01f ? (_savedChatOrigPos.y + lineH * lines) : _savedChatOrigPos.y;
                        if (vanillaWantsOffset)
                            targetY = Mathf.Max(pos.y, targetY);
                        targetPos = new Vector2(_savedChatOrigPos.x, targetY);
                    }

                    if (Mathf.Abs(pos.x - targetPos.x) > eps || Mathf.Abs(pos.y - targetPos.y) > eps)
                    {
                        log.SetPosition(targetPos);
                        if (!_loggedChatLift)
                        {
                            _loggedChatLift = true;
                            Plugin.Logger.LogInfo($"[ChatPos] Repositioned chat box: orig=({_savedChatOrigPos.x:F1},{_savedChatOrigPos.y:F1}) -> new=({targetPos.x:F1},{targetPos.y:F1})");
                        }
                    }
                }
                else
                {
                    float restoreY = vanillaWantsOffset ? pos.y : _savedChatOrigPos.y;
                    if (Mathf.Abs(pos.x - _savedChatOrigPos.x) > eps || Mathf.Abs(pos.y - restoreY) > eps)
                    {
                        log.SetPosition(new Vector2(_savedChatOrigPos.x, restoreY));
                    }
                }
            }
            catch { }
        }

        /// <summary>
        /// Runs in LateUpdate AFTER NavMarkerLayer.Update() so GTFO's vanilla teammate marker
        /// (yellow name, square icon, and look-at HP/ammo/bot-status hover card) can NEVER pop back up!
        /// Cost when hidden: 3 boolean activeSelf checks (~0.0001ms).
        /// </summary>
        private void EnforceHideVanillaTeammateMarkersLate()
        {
            if (!_wantChatLift || !Plugin.CfgEnable2017Nameplates.Value) return;
            for (int i = 0; i < 3; i++)
            {
                var m = _cachedTeammateMarkers[i];
                if (m == null) continue;
                try
                {
                    if (m.WasCollected)
                    {
                        _cachedTeammateMarkers[i] = null;
                        continue;
                    }
                    if (m.gameObject != null && m.gameObject.activeSelf)
                    {
                        m.SetVisible(false);
                        m.gameObject.SetActive(false);
                    }
                }
                catch { }
            }
        }

        private Camera GetWorldCameraCached(PlayerAgent localPlayer)
        {
            if (_cachedWorldCam != null && !_cachedWorldCam.WasCollected && _cachedWorldCam.isActiveAndEnabled)
                return _cachedWorldCam;

            Camera cam = null;
            try { cam = localPlayer?.FPSCamera != null ? localPlayer.FPSCamera.m_camera : null; } catch { }
            if (cam == null) cam = Camera.main;
            _cachedWorldCam = cam;
            return cam;
        }

        private void HandleHotkeys()
        {
            try
            {
                if (Input.GetKeyDown(Plugin.CfgToggleModKey.Value))
                {
                    Plugin.CfgEnabled.Value = !Plugin.CfgEnabled.Value;
                    Plugin.Logger.LogInfo($"2017 Prototype HUD: {(Plugin.CfgEnabled.Value ? "ON" : "OFF")}");
                }
                if (Input.GetKeyDown(Plugin.CfgToggleVanillaKey.Value))
                {
                    Plugin.CfgHideVanillaHud.Value = !Plugin.CfgHideVanillaHud.Value;
                    Plugin.Logger.LogInfo($"Hide Vanilla HUD: {(Plugin.CfgHideVanillaHud.Value ? "ON" : "OFF")}");
                }
                if (Input.GetKeyDown(Plugin.CfgToggle3DCamKey.Value))
                {
                    Plugin.CfgUse3DVisorCamera.Value = !Plugin.CfgUse3DVisorCamera.Value;
                    ApplyRenderModeAndCurvature();
                    Plugin.Logger.LogInfo($"3D Perspective Visor Camera: {(Plugin.CfgUse3DVisorCamera.Value ? "ON" : "OFF (2D Overlay)")}");
                }
            }
            catch { }
        }

        private static bool IsGameplayFocusState()
        {
            try
            {
                var st = FocusStateManager.CurrentState;
                return st == eFocusState.FPS
                    || st == eFocusState.FPS_TypingInChat
                    || st == eFocusState.FPS_CommunicationDialog
                    || st == eFocusState.Dead;
            }
            catch
            {
                return false;
            }
        }

        private void UpdateVanillaHudVisibility(bool hide)
        {
            try
            {
                var pl = GuiManager.Current?.m_playerLayer;
                if (pl == null) return;

                Vector3 targetScale = hide ? Vector3.zero : Vector3.one;
                SetCompScaleIfDifferent(pl.m_playerStatus, targetScale);
                SetCompScaleIfDifferent(pl.Inventory, targetScale);
                SetCompScaleIfDifferent(pl.m_compass, targetScale);
                SetCompScaleIfDifferent(pl.m_wardenObjective, targetScale);
                _vanillaHidden = hide;
            }
            catch { }
        }

        private void UpdateVanillaCrosshairVisibility(bool hide)
        {
            try
            {
                var cl = GuiManager.Current?.m_crosshairLayer;
                var circle = cl?.m_circleCrosshair;
                if (circle?.m_crosshairImage != null)
                {
                    Vector3 target = hide ? Vector3.zero : Vector3.one;
                    var t = circle.m_crosshairImage.transform;
                    if ((t.localScale - target).sqrMagnitude > 0.001f)
                        t.localScale = target;
                    _vanillaCrosshairHidden = hide;
                }
            }
            catch { }
        }

        private void RestoreVanillaTeammateMarkers()
        {
            for (int i = 0; i < 3; i++) _cachedTeammateMarkers[i] = null;
            try
            {
                var agents = PlayerManager.PlayerAgentsInLevel;
                if (agents == null) return;
                for (int i = 0; i < agents.Count; i++)
                {
                    var a = agents[i];
                    if (a == null || a.IsLocallyOwned) continue;
                    var nav = a.NavMarker;
                    if (nav == null) continue;
                    nav.AllowExtraPlayerInfo = true;
                    var marker = nav.m_marker;
                    if (marker != null)
                    {
                        if (marker.gameObject != null && !marker.gameObject.activeSelf)
                            marker.gameObject.SetActive(true);
                        marker.SetVisible(true);
                        if (marker.transform.localScale.sqrMagnitude < 0.01f)
                            marker.transform.localScale = Vector3.one;
                    }
                }
            }
            catch { }
        }

        private static void SetCompScaleIfDifferent(Component comp, Vector3 scale)
        {
            if (comp != null && comp.transform != null)
            {
                if ((comp.transform.localScale - scale).sqrMagnitude > 0.001f)
                    comp.transform.localScale = scale;
            }
        }

        private static void SetTextIfChanged(TextMeshProUGUI tmp, ref string cache, string next)
        {
            if (next == null) next = string.Empty;
            if (string.Equals(cache, next, StringComparison.Ordinal)) return;
            cache = next;
            tmp.text = next;
        }

        private static Color GetVisorColorForSlot(int slot)
        {
            int idx = Mathf.Abs(slot) % 4;
            try
            {
                Color gameCol = PlayerManager.GetStaticPlayerColor(idx);
                if (gameCol.r + gameCol.g + gameCol.b > 0.15f)
                {
                    return new Color(
                        Mathf.Lerp(gameCol.r, 0.85f, 0.12f),
                        Mathf.Lerp(gameCol.g, 0.85f, 0.12f),
                        Mathf.Lerp(gameCol.b, 0.85f, 0.12f),
                        0.82f);
                }
            }
            catch { }
            return SlotVisorColors[idx];
        }

        private CachedMateInfo GetOrUpdateMateInfo(PlayerAgent mate)
        {
            IntPtr ptr = mate.Pointer;
            string raw = mate.PlayerName ?? string.Empty;
            float now = Time.unscaledTime;

            if (!_mateCache.TryGetValue(ptr, out var info))
            {
                info = new CachedMateInfo();
                _mateCache[ptr] = info;
            }

            if (!string.Equals(info.RawName, raw, StringComparison.Ordinal) || string.IsNullOrEmpty(info.TitleName))
            {
                info.RawName = raw;
                string cleaned = string.IsNullOrWhiteSpace(raw)
                    ? GetDefaultPrisonerTitleCase(mate.CharacterID)
                    : BotPrefixRegex.Replace(StripRichTextFast(raw), string.Empty).Trim();

                if (string.IsNullOrWhiteSpace(cleaned))
                    cleaned = GetDefaultPrisonerTitleCase(mate.CharacterID);

                info.TitleName = cleaned.Length > 14 ? cleaned.Substring(0, 14) : cleaned;
                string upper = cleaned.ToUpperInvariant();
                info.UpperName = upper.Length > 12 ? upper.Substring(0, 12) : upper;
            }

            if (now >= info.NextToolRefreshTime || string.IsNullOrEmpty(info.ToolName))
            {
                info.NextToolRefreshTime = now + 2.0f;
                info.ToolName = GetTeammateToolName(mate);
            }

            return info;
        }

        // =====================================================================
        // LIVE FEATURE UPDATERS
        // =====================================================================
        private void UpdateCrosshairAndHitmarker(float dt)
        {
            bool enabled = Plugin.CfgEnable2017Crosshair.Value;
            if (!enabled)
            {
                if (_reticleRootObj.activeSelf) _reticleRootObj.SetActive(false);
                if (_hitmarkerObj.activeSelf) _hitmarkerObj.SetActive(false);
                return;
            }

            bool showReticle = true;
            try
            {
                var circle = GuiManager.Current?.m_crosshairLayer?.m_circleCrosshair;
                if (circle != null) showReticle = circle.m_selfVisible;
            }
            catch { }

            if (_reticleRootObj.activeSelf != showReticle)
                _reticleRootObj.SetActive(showReticle);

            if (showReticle)
            {
                if (HudDataBridge.ReticleKick > 0.001f)
                    HudDataBridge.ReticleKick = Mathf.MoveTowards(HudDataBridge.ReticleKick, 0f, dt * 7.5f);

                float gap = 11f + HudDataBridge.ReticleKick * 12f;
                if (Mathf.Abs(gap - _lastReticleGap) > 0.05f)
                {
                    _lastReticleGap = gap;
                    _retTickTop.anchoredPosition = new Vector2(0f, gap);
                    _retTickBottom.anchoredPosition = new Vector2(0f, -gap);
                    _retTickLeft.anchoredPosition = new Vector2(-gap, 0f);
                    _retTickRight.anchoredPosition = new Vector2(gap, 0f);
                }
            }

            if (HudDataBridge.HitmarkerTimer > 0f)
            {
                HudDataBridge.HitmarkerTimer = Mathf.Max(0f, HudDataBridge.HitmarkerTimer - dt);
                float t = HudDataBridge.HitmarkerDuration > 0.001f
                    ? HudDataBridge.HitmarkerTimer / HudDataBridge.HitmarkerDuration
                    : 0f;

                if (!_hitmarkerObj.activeSelf) _hitmarkerObj.SetActive(true);
                Color col = HudDataBridge.HitmarkerColor;
                col.a *= Mathf.Clamp01(t * 1.4f);
                _hitmarkerImg.color = col;
                float s = Mathf.Lerp(0.92f, HudDataBridge.HitmarkerScaleBoost, t);
                _hitmarkerRect.localScale = new Vector3(s, s, 1f);
            }
            else if (_hitmarkerObj.activeSelf)
            {
                _hitmarkerObj.SetActive(false);
            }
        }

        private void RestoreVanillaInteractPrompt()
        {
            try
            {
                var prompt = GuiManager.Current?.m_interactionLayer?.m_interactPrompt;
                if (prompt != null && prompt.transform != null && prompt.transform.localScale.sqrMagnitude < 0.01f)
                    prompt.transform.localScale = Vector3.one;
                _vanillaPromptHidden = false;
            }
            catch { }
        }

        private void Update2017InteractPrompt()
        {
            if (_interactPromptObj == null) return;
            if (!Plugin.CfgEnable2017InteractPrompt.Value)
            {
                if (_interactPromptObj.activeSelf) _interactPromptObj.SetActive(false);
                if (_vanillaPromptHidden) RestoreVanillaInteractPrompt();
                return;
            }

            try
            {
                var il = GuiManager.Current?.m_interactionLayer;
                var vanillaPrompt = il?.m_interactPrompt;
                bool visible = il != null && il.InteractPromptVisible && vanillaPrompt != null;

                if (vanillaPrompt != null && vanillaPrompt.transform != null)
                {
                    if (vanillaPrompt.transform.localScale.sqrMagnitude > 0.001f)
                    {
                        vanillaPrompt.transform.localScale = Vector3.zero;
                        _vanillaPromptHidden = true;
                    }
                }

                if (!visible)
                {
                    if (_interactPromptObj.activeSelf) _interactPromptObj.SetActive(false);
                    return;
                }

                // GTFO writes real live prompt text into PUI_InteractionPrompt.m_charBuffer via TMP.SetCharArray
                // (leaving m_headerText.text stuck on the Unity prefab placeholder "SWAP MEDIPACK(70%) FOR AMMOPACK (100%)"!).
                string raw = null;
                bool textChanged = false;
                var cb = vanillaPrompt.m_charBuffer;
                if (cb != null && cb.Length > 0 && cb.CharArray != null)
                {
                    int len = Mathf.Min(cb.Length, cb.CharArray.Length);
                    var arr = cb.CharArray;
                    int hash = 17;
                    for (int i = 0; i < len; i++)
                        hash = hash * 31 + arr[i];

                    if (len != _lastInteractLen || hash != _lastInteractHash)
                    {
                        _lastInteractLen = len;
                        _lastInteractHash = hash;
                        _sbShared.Clear();
                        for (int i = 0; i < len; i++)
                            _sbShared.Append(arr[i]);
                        raw = _sbShared.ToString();
                        textChanged = true;
                    }
                    else
                    {
                        raw = _lastInteractRaw;
                    }
                }
                else if (vanillaPrompt.m_headerText != null)
                {
                    // Fallback: GetParsedText() reads the actual rendered TMP mesh text (never stale prefab .text!)
                    string parsed = vanillaPrompt.m_headerText.GetParsedText();
                    if (!string.IsNullOrEmpty(parsed))
                    {
                        raw = parsed;
                        textChanged = !string.Equals(raw, _lastInteractRaw, StringComparison.Ordinal);
                    }
                }

                if (string.IsNullOrWhiteSpace(raw))
                {
                    if (_interactPromptObj.activeSelf) _interactPromptObj.SetActive(false);
                    return;
                }

                if (!_interactPromptObj.activeSelf)
                    _interactPromptObj.SetActive(true);

                if (textChanged && !string.Equals(raw, _lastInteractRaw, StringComparison.Ordinal))
                {
                    _lastInteractRaw = raw;
                    string clean = StripTagsPreserveNewlines(raw);
                    string line1 = string.Empty;
                    string line2 = string.Empty;

                    int nl = clean.IndexOf('\n');
                    if (nl >= 0)
                    {
                        line1 = clean.Substring(0, nl).Trim();
                        line2 = clean.Substring(nl + 1).Replace('\n', ' ').Trim();
                    }
                    else
                    {
                        line1 = clean.Trim();
                    }

                    if (string.IsNullOrEmpty(line1) && !string.IsNullOrEmpty(line2))
                    {
                        line1 = line2;
                        line2 = string.Empty;
                    }

                    line1 = line1.ToUpperInvariant();
                    line2 = line2.ToUpperInvariant();

                    SetTextIfChanged(_interactActionTxt, ref _lastInteractAction, line1);
                    SetTextIfChanged(_interactKeyTxt, ref _lastInteractKey, line2);

                    // Auto-size width neatly (count CJK wide chars as 1.8x) between 280px and 480px
                    float maxUnits = Mathf.Max(MeasureDisplayUnits(line1), MeasureDisplayUnits(line2));
                    float targetW = Mathf.Clamp(110f + maxUnits * 12.0f, 280f, 480f);
                    if (Mathf.Abs(_interactPromptRect.sizeDelta.x - targetW) > 4f)
                        _interactPromptRect.sizeDelta = new Vector2(targetW, 54f);
                }

                // Sync live hold progress from vanilla SpriteRenderer timer
                float fill = 0f;
                var timer = vanillaPrompt.m_timer;
                if (timer != null && timer.gameObject.activeInHierarchy && timer.color.a > 0.01f && vanillaPrompt.m_timerWidthMax > 0.001f)
                {
                    fill = Mathf.Clamp01(timer.size.x / vanillaPrompt.m_timerWidthMax);
                }

                if (Mathf.Abs(fill - _lastInteractFill) > 0.004f)
                {
                    _lastInteractFill = fill;
                    _interactFillImg.fillAmount = fill;
                }
            }
            catch { }
        }

        private static float MeasureDisplayUnits(string s)
        {
            if (string.IsNullOrEmpty(s)) return 0f;
            float units = 0f;
            for (int i = 0; i < s.Length; i++)
                units += s[i] > 0x2E80 ? 1.8f : 1.0f;
            return units;
        }

        private static string StripTagsPreserveNewlines(string input)
        {
            if (string.IsNullOrEmpty(input)) return string.Empty;
            if (input.IndexOf('<') < 0 && input.IndexOf('\r') < 0)
                return input;

            _sbShared.Clear();
            bool inTag = false;
            for (int i = 0; i < input.Length; i++)
            {
                char c = input[i];
                if (c == '<') { inTag = true; continue; }
                if (c == '>') { inTag = false; continue; }
                if (inTag) continue;
                if (c == '\r') continue;
                _sbShared.Append(c);
            }
            return _sbShared.ToString();
        }

        private void UpdateTeammateNameplates(PlayerAgent localPlayer, Camera worldCam)
        {
            bool enabled = Plugin.CfgEnable2017Nameplates.Value;
            if (!enabled || worldCam == null)
            {
                for (int i = 0; i < 3; i++)
                    if (_nameplates[i].Root.activeSelf) _nameplates[i].Root.SetActive(false);
                if (!enabled && _suppressedVanillaMarkers)
                {
                    RestoreVanillaTeammateMarkers();
                    _suppressedVanillaMarkers = false;
                }
                return;
            }

            var agents = PlayerManager.PlayerAgentsInLevel;
            int idx = 0;
            Vector3 camPos = worldCam.transform.position;

            if (agents != null)
            {
                for (int i = 0; i < agents.Count && idx < 3; i++)
                {
                    var mate = agents[i];
                    if (mate == null || mate.IsLocallyOwned) continue;

                    var ui = _nameplates[idx];
                    idx++;

                    Vector3 worldPos = mate.EyePosition + Vector3.up * 0.42f;
                    Vector3 vp = worldCam.WorldToViewportPoint(worldPos);
                    float distSq = (camPos - worldPos).sqrMagnitude;
                    bool visible = vp.z > 0.35f && distSq > 1.44f && distSq < 3025f
                        && vp.x > 0.03f && vp.x < 0.97f && vp.y > 0.04f && vp.y < 0.96f;

                    if (ui.Root.activeSelf != visible)
                        ui.Root.SetActive(visible);

                    if (!visible) continue;

                    ui.Rect.anchoredPosition = new Vector2(
                        (vp.x - 0.5f) * 1920f,
                        (vp.y - 0.5f) * 1080f);

                    var info = GetOrUpdateMateInfo(mate);
                    SetTextIfChanged(ui.NameTxt, ref ui.LastName, info.TitleName);

                    float dist = Mathf.Sqrt(distSq);
                    float alpha = Mathf.Clamp(1.05f - dist / 65f, 0.45f, 0.92f);
                    bool alive = mate.Alive;
                    if (alive != ui.LastAlive || Mathf.Abs(alpha - ui.LastAlpha) > 0.04f)
                    {
                        ui.LastAlive = alive;
                        ui.LastAlpha = alpha;
                        if (!alive)
                        {
                            ui.NameTxt.color = new Color(0.95f, 0.32f, 0.26f, alpha);
                            ui.DotImg.color = new Color(0.98f, 0.26f, 0.20f, alpha);
                        }
                        else
                        {
                            ui.NameTxt.color = new Color(0.93f, 0.96f, 0.98f, alpha);
                            ui.DotImg.color = new Color(0.95f, 0.99f, 1f, alpha);
                        }
                    }
                }
            }

            for (int j = idx; j < 3; j++)
            {
                if (_nameplates[j].Root.activeSelf)
                    _nameplates[j].Root.SetActive(false);
            }
        }

        private void UpdateCompassAndSquadCones(PlayerAgent localPlayer)
        {
            if (localPlayer.FPSCamera == null) return;
            Vector3 localFwd = localPlayer.FPSCamera.FlatForward;
            if (localFwd.sqrMagnitude < 0.0001f) localFwd = localPlayer.FPSCamera.Forward;

            float localYaw = Mathf.Atan2(localFwd.x, localFwd.z) * Mathf.Rad2Deg;
            _compassRingRect.localEulerAngles = new Vector3(0f, 0f, localYaw);

            int localSlot = localPlayer.PlayerSlotIndex;
            if (_lastLocalColorSlot != localSlot)
            {
                _lastLocalColorSlot = localSlot;
                _localCompassConeImg.color = GetVisorColorForSlot(localSlot);
            }

            var agents = PlayerManager.PlayerAgentsInLevel;
            int coneIdx = 0;
            if (agents != null)
            {
                for (int i = 0; i < agents.Count && coneIdx < 3; i++)
                {
                    var mate = agents[i];
                    if (mate == null || mate.IsLocallyOwned) continue;

                    var coneObj = _teammateConeRects[coneIdx].gameObject;
                    if (!mate.Alive)
                    {
                        if (coneObj.activeSelf) coneObj.SetActive(false);
                        coneIdx++;
                        continue;
                    }

                    Vector3 mateDir = mate.TargetLookDir;
                    if (mateDir.sqrMagnitude < 0.001f) mateDir = mate.Forward;
                    if (mateDir.sqrMagnitude < 0.001f && mate.transform != null) mateDir = mate.transform.forward;

                    float mateYaw = Mathf.Atan2(mateDir.x, mateDir.z) * Mathf.Rad2Deg;
                    float relYaw = mateYaw - localYaw;

                    if (!coneObj.activeSelf) coneObj.SetActive(true);
                    _teammateConeRects[coneIdx].localEulerAngles = new Vector3(0f, 0f, -relYaw);

                    int mSlot = mate.PlayerSlotIndex;
                    if (_lastMateColorSlots[coneIdx] != mSlot)
                    {
                        _lastMateColorSlots[coneIdx] = mSlot;
                        Color mateCol = GetVisorColorForSlot(mSlot);
                        mateCol.a = 0.72f;
                        _teammateConeImgs[coneIdx].color = mateCol;
                    }
                    coneIdx++;
                }
            }

            for (int j = coneIdx; j < 3; j++)
            {
                if (_teammateConeRects[j].gameObject.activeSelf)
                    _teammateConeRects[j].gameObject.SetActive(false);
            }
        }

        private void UpdateHelmetSway(PlayerAgent localPlayer, float dt)
        {
            if (_hudRoot == null) return;
            if (!Plugin.CfgHelmetSway.Value)
            {
                _inertiaOffset = Vector2.zero;
                _hasLastCamAngles = false;
                if (_hudRoot.anchoredPosition.sqrMagnitude > 0.001f)
                    _hudRoot.anchoredPosition = Vector2.zero;
                return;
            }

            // Feature 5A: Camera turn angular lag (smooth visor helmet inertia!)
            if (localPlayer.FPSCamera != null)
            {
                Vector3 fwd = localPlayer.FPSCamera.Forward;
                float curYaw = Mathf.Atan2(fwd.x, fwd.z) * Mathf.Rad2Deg;
                float curPitch = Mathf.Asin(Mathf.Clamp(fwd.y, -1f, 1f)) * Mathf.Rad2Deg;
                if (_hasLastCamAngles)
                {
                    float dYaw = Mathf.DeltaAngle(_lastCamYaw, curYaw);
                    float dPitch = curPitch - _lastCamPitch;
                    // Trail slightly opposite to turn direction
                    _inertiaOffset.x = Mathf.Clamp(_inertiaOffset.x - dYaw * 1.15f, -18f, 18f);
                    _inertiaOffset.y = Mathf.Clamp(_inertiaOffset.y - dPitch * 0.95f, -12f, 12f);
                }
                _lastCamYaw = curYaw;
                _lastCamPitch = curPitch;
                _hasLastCamAngles = true;
            }

            // Feature 5B: Weapon firing & hit micro-jolt impulse
            if (HudDataBridge.ReticleKick > _lastObservedKick + 0.12f)
            {
                float impulse = (HudDataBridge.ReticleKick - _lastObservedKick) * 5.2f;
                _inertiaOffset.y = Mathf.Clamp(_inertiaOffset.y - impulse, -14f, 14f);
                _inertiaOffset.x = Mathf.Clamp(_inertiaOffset.x + Mathf.Sin(Time.unscaledTime * 73f) * impulse * 0.35f, -18f, 18f);
            }
            _lastObservedKick = HudDataBridge.ReticleKick;

            if (HudDataBridge.DamageFlashAlpha > _lastObservedDamageAlpha + 0.15f)
            {
                _inertiaOffset.y = Mathf.Clamp(_inertiaOffset.y - 10f, -16f, 16f);
            }
            _lastObservedDamageAlpha = HudDataBridge.DamageFlashAlpha;

            // Spring-decay inertia smoothly back toward zero
            _inertiaOffset = Vector2.Lerp(_inertiaOffset, Vector2.zero, Mathf.Clamp01(dt * 9.5f));

            Vector3 sway = HudDataBridge.MovementSway;
            Vector2 target = new Vector2(
                Mathf.Clamp(sway.x * 200f + _inertiaOffset.x, -28f, 28f),
                Mathf.Clamp(sway.y * 180f + _inertiaOffset.y, -20f, 20f));
            Vector2 cur = _hudRoot.anchoredPosition;
            if ((target - cur).sqrMagnitude > 0.02f)
            {
                _hudRoot.anchoredPosition = Vector2.Lerp(cur, target, Mathf.Clamp01(dt * 12f));
            }
        }

        private void UpdateDamageFlash(float dt)
        {
            if (_damageFlashObj == null) return;
            if (HudDataBridge.DamageFlashAlpha > 0.001f)
            {
                if (!_damageFlashObj.activeSelf) _damageFlashObj.SetActive(true);
                HudDataBridge.DamageFlashAlpha = Mathf.MoveTowards(HudDataBridge.DamageFlashAlpha, 0f, dt * 2.4f);
                _damageFlashImg.color = new Color(0.86f, 0.09f, 0.07f, HudDataBridge.DamageFlashAlpha * 0.36f);
            }
            else if (_damageFlashObj.activeSelf)
            {
                _damageFlashObj.SetActive(false);
            }
        }

        private void UpdateWarningPulse(float dt)
        {
            if (_warningBannerObj == null || !_warningBannerObj.activeSelf) return;
            _warningPulseTimer += dt;
            if (_warningPulseTimer < 0.042f) return; // Clean 24 Hz strobe — zero 220 FPS churn!
            _warningPulseTimer = 0f;

            // Crisp 1:23 backlit red-orange annunciator lamp ON/OFF flash cycle!
            float s = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 7.2f);
            float lit = Mathf.Clamp01(Mathf.Pow(s, 1.45f));
            if (_warningLitGroup != null)
                _warningLitGroup.alpha = lit;
            if (_warningTxt != null)
                _warningTxt.color = Color.Lerp(ColWarningRed, ColWarningLitText, lit);
        }

        private void UpdateLocalHealth(PlayerAgent localPlayer)
        {
            bool alive = localPlayer.Alive;
            float hpRel = alive && localPlayer.Damage != null
                ? Mathf.Clamp01(localPlayer.Damage.GetHealthRel())
                : 0f;

            if (alive == _lastLocalAlive && Mathf.Abs(hpRel - _lastLocalHpRel) < 0.002f)
                return;

            _lastLocalAlive = alive;
            _lastLocalHpRel = hpRel;

            // Feature 4: Authentic 2017 1:19 narrow crimson dashes when critical (14px min half-width!)
            float halfW = Mathf.Lerp(14f, 305f, hpRel);
            _healthLeftRect.sizeDelta = new Vector2(halfW, 4f);
            _healthRightRect.sizeDelta = new Vector2(halfW, 4f);

            bool critical = hpRel <= 0.25f || !alive;
            bool damaged = !critical && hpRel < 0.78f;

            Color barCol;
            Color glowCol;
            if (critical)
            {
                barCol = new Color(0.98f, 0.20f, 0.14f, 0.98f);
                glowCol = new Color(0.98f, 0.14f, 0.08f, 0.88f);
            }
            else if (damaged)
            {
                barCol = new Color(1f, 0.91f, 0.87f, 0.96f);
                glowCol = new Color(0.96f, 0.48f, 0.34f, 0.52f);
            }
            else
            {
                barCol = new Color(0.95f, 0.98f, 1f, 0.96f);
                glowCol = new Color(0.70f, 0.88f, 0.96f, 0.46f);
            }

            _healthLeftImg.color = barCol;
            _healthRightImg.color = barCol;
            _healthLeftGlow.color = glowCol;
            _healthRightGlow.color = glowCol;
            _healthRailImg.color = critical
                ? new Color(0.95f, 0.62f, 0.58f, 0.42f)
                : new Color(0.84f, 0.90f, 0.94f, hpRel < 0.98f ? 0.34f : 0.08f);

            if (_warningBannerObj.activeSelf != critical)
                _warningBannerObj.SetActive(critical);
        }

        private static int GetExactSentryBulletsCached(HudDataBridge.TrackedSentry entry)
        {
            var sg = entry.Instance;
            if (sg == null) return 0;

            float ammoFloat = sg.Ammo;
            if (ammoFloat <= 0.0001f || sg.m_ammoDepleatedWarning)
            {
                entry.LastAmmoFloat = ammoFloat;
                entry.CachedBullets = 0;
                return 0;
            }

            // Lock onto the turret's TRUE untagged base CostOfBullet (from its owner's AmmoStorage.ClassAmmo,
            // or max observed sg.CostOfBullet) so Bio-Tracker target-tagging (CostOfBulletTagMulti) and
            // RenderTexture screen sync lag NEVER make the bullet count jump up from e.g. 10 -> 20!
            float cost = entry.BaseCostOfBullet;
            if (cost <= 0.0001f)
            {
                try
                {
                    var bp = sg.m_belongsToBackpack;
                    if (bp != null && bp.AmmoStorage != null && bp.AmmoStorage.ClassAmmo != null)
                    {
                        float bpCost = bp.AmmoStorage.ClassAmmo.CostOfBullet;
                        if (bpCost > 0.0001f)
                            cost = bpCost;
                    }
                }
                catch { }

                if (cost <= 0.0001f && sg.CostOfBullet > 0.0001f)
                    cost = sg.CostOfBullet;

                if (cost > 0.0001f)
                    entry.BaseCostOfBullet = cost;
            }
            else if (sg.CostOfBullet > cost + 0.001f)
            {
                // If turret was first registered while aiming at a Bio-Tagged target (lower tagged cost),
                // upgrade cleanly to the true untagged base CostOfBullet once observed!
                cost = sg.CostOfBullet;
                entry.BaseCostOfBullet = cost;
            }

            if (entry.CachedBullets >= 0 && Mathf.Abs(ammoFloat - entry.LastAmmoFloat) < 0.0001f)
                return entry.CachedBullets;

            entry.LastAmmoFloat = ammoFloat;
            int exact = cost > 0.0001f
                ? Mathf.Max(0, Mathf.FloorToInt(ammoFloat / cost + 0.001f))
                : Mathf.Max(0, Mathf.FloorToInt(ammoFloat));
            entry.CachedBullets = exact;
            return exact;
        }

        private static bool TryParseFirstIntSkipTags(string s, out int value)
        {
            value = 0;
            bool inTag = false;
            bool foundDigit = false;
            int acc = 0;
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if (c == '<') { inTag = true; continue; }
                if (c == '>') { inTag = false; continue; }
                if (inTag) continue;
                if (c == '\n' || c == '\r')
                {
                    if (foundDigit) break;
                    continue;
                }
                if (c >= '0' && c <= '9')
                {
                    foundDigit = true;
                    acc = acc * 10 + (c - '0');
                }
                else if (foundDigit)
                {
                    break;
                }
            }
            value = acc;
            return foundDigit;
        }

        private void UpdateAllSentries(PlayerAgent localPlayer, Camera worldCam, float dt)
        {
            if (HudDataBridge.ActiveSentries.Count == 0)
            {
                if (_sentryPanelObj.activeSelf) _sentryPanelObj.SetActive(false);
                HideAllWorldSentryHolos();
                return;
            }

            Vector3 playerPos = localPlayer.Position;
            _liveSentriesBuf.Clear();
            _deadSentryKeysBuf.Clear();

            foreach (var kv in HudDataBridge.ActiveSentries)
            {
                var entry = kv.Value;
                var sg = entry?.Instance;
                if (sg == null || sg.WasCollected || sg.gameObject == null || !sg.gameObject.activeInHierarchy)
                {
                    _deadSentryKeysBuf.Add(kv.Key);
                    continue;
                }

                bool isLocal = entry.IsLocal;
                if (!isLocal)
                {
                    try
                    {
                        if (sg.m_belongsToBackpack != null && sg.m_belongsToBackpack.IsLocal)
                        {
                            isLocal = true;
                            entry.IsLocal = true;
                        }
                    }
                    catch { }
                }

                float dSq = (sg.transform.position - playerPos).sqrMagnitude;
                bool firing = false;
                bool hasTarget = false;
                try
                {
                    firing = sg.m_isFiring;
                    hasTarget = firing || (sg.m_detection != null && sg.m_detection.HasTarget);
                }
                catch { }
                _liveSentriesBuf.Add(new LiveSentryInfo
                {
                    Sg = sg,
                    Entry = entry,
                    IsLocal = isLocal,
                    DistSq = dSq,
                    IsFiring = firing,
                    HasTarget = hasTarget
                });
            }

            for (int i = 0; i < _deadSentryKeysBuf.Count; i++)
                HudDataBridge.ActiveSentries.Remove(_deadSentryKeysBuf[i]);

            int liveCount = _liveSentriesBuf.Count;
            bool anyActive = liveCount > 0;
            if (_sentryPanelObj.activeSelf != anyActive)
                _sentryPanelObj.SetActive(anyActive);

            if (!anyActive)
            {
                HideAllWorldSentryHolos();
                return;
            }

            int primaryIdx = 0;
            for (int i = 1; i < liveCount; i++)
            {
                var cur = _liveSentriesBuf[i];
                var best = _liveSentriesBuf[primaryIdx];
                bool better = false;
                if (cur.IsLocal != best.IsLocal) better = cur.IsLocal;
                else if (cur.IsFiring != best.IsFiring) better = cur.IsFiring;
                else if (cur.HasTarget != best.HasTarget) better = cur.HasTarget;
                else better = cur.DistSq < best.DistSq;
                if (better) primaryIdx = i;
            }

            var primaryInfo = _liveSentriesBuf[primaryIdx];
            var primary = primaryInfo.Sg;
            int primaryBullets = GetExactSentryBulletsCached(primaryInfo.Entry);
            bool primaryEmpty = primaryBullets <= 0 || primary.m_ammoDepleatedWarning;
            bool primaryFiring = !primaryEmpty && primaryInfo.IsFiring;
            bool primaryTarget = !primaryEmpty && !primaryFiring && primaryInfo.HasTarget;

            // Auto-localize SENTRY GUN STATUS to match GTFO's current client language (Traditional / Simplified Chinese vs English!)
            // Low-HP WARNING lamp remains authentic 2017 English!
            Localization.Language lang = Localization.Language.English;
            try
            {
                var locSvc = Localization.Text.TextLocalizationService;
                if (locSvc != null)
                    lang = locSvc.CurrentLanguage;
            }
            catch { }

            string titleStr;
            string statusStr;
            string ammoStr;
            if (lang == Localization.Language.Chinese_Traditional)
            {
                titleStr = liveCount > 1 ? $"自動砲台狀態 [{liveCount} 座運作中]" : "自動砲台狀態";
                statusStr = primaryEmpty
                    ? "狀態：<color=#EE3328>彈藥耗盡</color>"
                    : primaryFiring
                        ? "狀態：<color=#F23828>正在向目標開火</color>"
                        : primaryTarget
                            ? "狀態：<color=#EB7A28>已鎖定目標</color>"
                            : "狀態：<color=#EBE034>正在掃描目標</color>";
                ammoStr = $"剩餘彈藥：{primaryBullets}";
            }
            else if (lang == Localization.Language.Chinese_Simplified)
            {
                titleStr = liveCount > 1 ? $"自动炮台状态 [{liveCount} 座运行中]" : "自动炮台状态";
                statusStr = primaryEmpty
                    ? "状态：<color=#EE3328>弹药耗尽</color>"
                    : primaryFiring
                        ? "状态：<color=#F23828>正在向目标开火</color>"
                        : primaryTarget
                            ? "状态：<color=#EB7A28>已锁定目标</color>"
                            : "状态：<color=#EBE034>正在扫描目标</color>";
                ammoStr = $"剩余弹药：{primaryBullets}";
            }
            else
            {
                titleStr = liveCount > 1
                    ? $"SENTRY GUN STATUS [{liveCount} ACTIVE]"
                    : "SENTRY GUN STATUS";
                statusStr = primaryEmpty
                    ? "STATUS: <color=#EE3328>Out of ammo</color>"
                    : primaryFiring
                        ? "STATUS: <color=#F23828>Firing at target</color>"
                        : primaryTarget
                            ? "STATUS: <color=#EB7A28>Target Aquired</color>"
                            : "STATUS: <color=#EBE034>Scanning for target</color>";
                ammoStr = $"AMMUNITION: {primaryBullets}";
            }

            SetTextIfChanged(_sentryTitleTxt, ref _lastSentryTitleTxt, titleStr);
            SetTextIfChanged(_sentryStatusTxt, ref _lastSentryStatusTxt, statusStr);
            SetTextIfChanged(_sentryAmmoTxt, ref _lastSentryAmmoTxt, ammoStr);

            // ZERO-BLUR 3D DUAL-PLANE HOLOGRAPHIC SENTRY DISPLAYS (rendered via post-process-free 3D _visorCam!)
            bool showHolo = Plugin.CfgShowWorldSentryAmmo.Value && worldCam != null;
            int usedHolos = 0;
            if (showHolo)
            {
                Vector3 camPos = worldCam.transform.position;
                float now = Time.unscaledTime;

                for (int i = 0; i < liveCount && usedHolos < MaxWorldSentries; i++)
                {
                    var info = _liveSentriesBuf[i];
                    var sg = info.Sg;
                    if (sg == null) continue;

                    Vector3 basePos = sg.transform.position;
                    Vector3 headPos = basePos + Vector3.up * 0.62f;
                    float dist = Vector3.Distance(camPos, headPos);
                    if (dist < 0.45f || dist > 50f)
                        continue;

                    // Lift cleanly above the vanilla green distance diamond at 6m-35m
                    float distLift = Mathf.Clamp((dist - 1.5f) * 0.032f, 0f, 0.72f);
                    Vector3 holoWorldPos = basePos + Vector3.up * (0.98f + distLift);
                    Vector3 vp = worldCam.WorldToViewportPoint(holoWorldPos);
                    if (vp.z <= 0.35f || vp.x < 0.03f || vp.x > 0.97f || vp.y < 0.04f || vp.y > 0.96f)
                        continue;

                    // Lightweight 12 Hz wall occlusion check (zero lag, hides cleanly behind walls/doors/pillars!)
                    if (now >= info.Entry.NextOcclusionCheckTime)
                    {
                        info.Entry.NextOcclusionCheckTime = now + 0.08f;
                        try
                        {
                            info.Entry.CachedOccluded = Physics.Linecast(camPos, headPos, LayerManager.MASK_WORLD);
                        }
                        catch
                        {
                            info.Entry.CachedOccluded = false;
                        }
                    }

                    if (info.Entry.CachedOccluded)
                        continue;

                    var ui = _sentryHoloPool[usedHolos];
                    usedHolos++;

                    if (!ui.Root.activeSelf)
                        ui.Root.SetActive(true);

                    // Instant razor-sharp screen-projected anchor inside our 3D perspective _visorCam (ZERO motion blur / TAA smear!)
                    ui.Rect.anchoredPosition = new Vector2(
                        (vp.x - 0.5f) * 1920f,
                        (vp.y - 0.5f) * 1080f);

                    // Instant 3D perspective tilt matching viewing angle + subtle 7° tactical cant (real front/back Z parallax!)
                    float yawTilt = Mathf.Clamp((vp.x - 0.5f) * -32f + 7f, -22f, 22f);
                    float pitchTilt = Mathf.Clamp((vp.y - 0.5f) * 20f, -14f, 14f);
                    ui.Rect.localEulerAngles = new Vector3(pitchTilt, yawTilt, 0f);

                    // Crisp readable scale from 1m close-up to 40m long-range (never tiny, never bloated!)
                    float scale = Mathf.Clamp(1.06f - dist * 0.014f, 0.62f, 1.04f);
                    ui.Rect.localScale = new Vector3(scale, scale, scale);

                    // Smooth long-range fade between 40m and 50m
                    float alpha = dist > 40f ? Mathf.Clamp01(1f - (dist - 40f) / 10f) : 1f;
                    if (Mathf.Abs(alpha - ui.LastAlpha) > 0.03f)
                    {
                        ui.LastAlpha = alpha;
                        ui.Group.alpha = alpha;
                    }

                    int bullets = GetExactSentryBulletsCached(info.Entry);
                    if (bullets > info.Entry.MaxBulletsSeen)
                        info.Entry.MaxBulletsSeen = bullets;

                    string bStr = bullets.ToString();
                    if (!string.Equals(ui.LastAmmoStr, bStr, StringComparison.Ordinal))
                    {
                        ui.LastAmmoStr = bStr;
                        ui.AmmoTxt.text = bStr;
                        ui.ShadowTxt.text = bStr;
                        ui.EchoTxt.text = bStr;
                    }

                    float ammoRel = info.Entry.MaxBulletsSeen > 0
                        ? Mathf.Clamp01((float)bullets / info.Entry.MaxBulletsSeen)
                        : (bullets > 0 ? 1f : 0f);
                    try
                    {
                        if (sg.AmmoMaxCap > 0.001f)
                            ammoRel = Mathf.Clamp01(sg.Ammo / sg.AmmoMaxCap);
                    }
                    catch { }

                    if (Mathf.Abs(ammoRel - ui.LastAmmoRel) > 0.01f)
                    {
                        ui.LastAmmoRel = ammoRel;
                        ui.BarFillImg.fillAmount = ammoRel;
                    }

                    bool isEmpty = bullets <= 0 || sg.m_ammoDepleatedWarning;
                    int statusState = isEmpty ? 3 : (info.IsFiring ? 2 : (info.HasTarget ? 1 : 0));
                    if (statusState != ui.LastStatusState)
                    {
                        ui.LastStatusState = statusState;
                        Color frontCol, echoCol, barCol, brCol;
                        switch (statusState)
                        {
                            case 3: // Out of ammo
                                frontCol = new Color(1.0f, 0.24f, 0.18f, 0.98f);
                                echoCol = new Color(1.0f, 0.14f, 0.10f, 0.34f);
                                barCol = new Color(0.96f, 0.20f, 0.14f, 0.92f);
                                brCol = new Color(1.0f, 0.28f, 0.22f, 0.50f);
                                break;
                            case 2: // Firing at target
                                frontCol = new Color(1.0f, 0.95f, 0.92f, 0.98f);
                                echoCol = new Color(1.0f, 0.34f, 0.18f, 0.30f);
                                barCol = new Color(0.98f, 0.28f, 0.18f, 0.94f);
                                brCol = new Color(1.0f, 0.42f, 0.26f, 0.48f);
                                break;
                            case 1: // Target acquired
                                frontCol = new Color(0.98f, 0.96f, 0.90f, 0.98f);
                                echoCol = new Color(0.96f, 0.62f, 0.22f, 0.28f);
                                barCol = new Color(0.94f, 0.56f, 0.18f, 0.92f);
                                brCol = new Color(0.95f, 0.68f, 0.34f, 0.44f);
                                break;
                            default: // Scanning for target
                                frontCol = new Color(0.95f, 0.99f, 1.0f, 0.98f);
                                echoCol = new Color(0.50f, 0.82f, 1.0f, 0.24f);
                                barCol = new Color(0.92f, 0.90f, 0.36f, 0.90f);
                                brCol = new Color(0.80f, 0.92f, 0.98f, 0.42f);
                                break;
                        }

                        ui.AmmoTxt.color = frontCol;
                        ui.EchoTxt.color = echoCol;
                        ui.BarFillImg.color = barCol;
                        ui.TetherImg.color = brCol;
                        for (int b = 0; b < ui.Brackets.Length; b++)
                            ui.Brackets[b].color = brCol;
                    }
                }
            }

            for (int j = usedHolos; j < MaxWorldSentries; j++)
            {
                if (_sentryHoloPool[j].Root.activeSelf)
                    _sentryHoloPool[j].Root.SetActive(false);
            }
        }

        private void HideAllWorldSentryHolos()
        {
            for (int i = 0; i < MaxWorldSentries; i++)
            {
                var h = _sentryHoloPool[i];
                if (h != null && h.Root != null && h.Root.activeSelf)
                    h.Root.SetActive(false);
            }
        }

        private void UpdateSquadCards(PlayerAgent localPlayer)
        {
            var agents = PlayerManager.PlayerAgentsInLevel;
            int cardIdx = 0;

            if (agents != null)
            {
                for (int i = 0; i < agents.Count && cardIdx < 3; i++)
                {
                    var agent = agents[i];
                    if (agent == null || agent.IsLocallyOwned) continue;

                    // Completely disable vanilla teammate NavMarker + look-at extra info popup (cached for LateUpdate!)
                    if (Plugin.CfgEnable2017Nameplates.Value)
                    {
                        try
                        {
                            var nav = agent.NavMarker;
                            if (nav != null)
                            {
                                if (nav.AllowExtraPlayerInfo)
                                    nav.AllowExtraPlayerInfo = false;
                                var vanillaMarker = nav.m_marker;
                                _cachedTeammateMarkers[cardIdx] = vanillaMarker;
                                if (vanillaMarker != null)
                                {
                                    if (vanillaMarker.IsVisible)
                                        vanillaMarker.SetVisible(false);
                                    if (vanillaMarker.gameObject != null && vanillaMarker.gameObject.activeSelf)
                                        vanillaMarker.gameObject.SetActive(false);
                                    _suppressedVanillaMarkers = true;
                                }
                            }
                        }
                        catch { }
                    }

                    var card = _squadCards[cardIdx];
                    if (!card.Root.activeSelf) card.Root.SetActive(true);

                    float hpRel = agent.Alive && agent.Damage != null
                        ? Mathf.Clamp01(agent.Damage.GetHealthRel())
                        : 0f;
                    int hpPct = agent.Alive ? Mathf.Clamp(Mathf.RoundToInt(hpRel * 100f), 1, 100) : 0;
                    bool isDowned = !agent.Alive || hpPct <= 0;

                    int variant = Mathf.Abs(agent.CharacterID) % 3;
                    if (card.LastVariant != variant)
                    {
                        card.LastVariant = variant;
                        card.HelmetPortrait.sprite = ProceduralSprites.HelmetPortraits[variant];
                        card.HelmetRedOverlay.sprite = ProceduralSprites.HelmetPortraits[variant];
                    }

                    int colorSlot = agent.PlayerSlotIndex;
                    if (card.LastColorSlot != colorSlot || card.LastDowned != isDowned)
                    {
                        card.LastColorSlot = colorSlot;
                        card.ColorPip.color = isDowned
                            ? new Color(0.90f, 0.16f, 0.14f, 0.5f)
                            : GetVisorColorForSlot(colorSlot);
                    }

                    if (isDowned)
                    {
                        float pulse = 0.84f + 0.16f * Mathf.Sin(Time.unscaledTime * 5.0f);
                        card.EmptyBg.color = new Color(0.82f * pulse, 0.06f, 0.06f, 0.92f);
                        if (!card.LastDowned || card.LastHpPct != 0)
                        {
                            card.HealthFill.fillAmount = 0f;
                            card.HelmetPortrait.color = new Color(0.85f, 0.18f, 0.14f, 0.96f);
                            if (!card.HelmetRedOverlay.gameObject.activeSelf)
                                card.HelmetRedOverlay.gameObject.SetActive(true);
                            card.HelmetRedOverlay.fillAmount = 1f;
                            card.HelmetRedOverlay.color = new Color(0.98f, 0.14f, 0.10f, 0.88f);
                            SetTextIfChanged(card.HpTxt, ref card.LastHpStr, "0<size=72%>%</size>");
                            card.HpTxt.color = new Color(0.98f, 0.34f, 0.28f, 0.94f);
                            card.NameTxt.color = new Color(0.76f, 0.80f, 0.84f, 0.62f);
                            card.ToolTxt.color = new Color(0.70f, 0.76f, 0.80f, 0.30f);
                        }
                    }
                    else
                    {
                        // Feature 3: Authentic 2017 1:19 "Top-Crimson / Bottom-White" diamond & split helmet glow!
                        bool lowUrgent = hpPct <= 35;
                        if (lowUrgent || card.LastDowned || card.LastHpPct != hpPct)
                        {
                            if (hpPct < 98)
                            {
                                float severity = Mathf.Clamp01((98f - hpPct) / 68f);
                                float pulse = lowUrgent ? (0.86f + 0.14f * Mathf.Sin(Time.unscaledTime * 5.4f)) : 1f;
                                card.EmptyBg.color = new Color(
                                    Mathf.Lerp(0.54f, 0.82f, severity) * pulse,
                                    Mathf.Lerp(0.08f, 0.06f, severity),
                                    Mathf.Lerp(0.08f, 0.06f, severity),
                                    Mathf.Lerp(0.82f, 0.92f, severity));
                                card.HealthFill.fillAmount = hpRel;
                                card.HealthFill.color = new Color(0.88f, 0.92f, 0.96f, 0.92f);
                                card.HelmetPortrait.color = Color.white;

                                if (!card.HelmetRedOverlay.gameObject.activeSelf)
                                    card.HelmetRedOverlay.gameObject.SetActive(true);
                                card.HelmetRedOverlay.fillAmount = Mathf.Clamp01(1f - hpRel);
                                card.HelmetRedOverlay.color = new Color(0.98f, 0.14f, 0.10f, (0.48f + 0.40f * severity) * pulse);
                            }
                            else
                            {
                                card.EmptyBg.color = ColDiamondDamagedEmpty;
                                card.HealthFill.fillAmount = 1f;
                                card.HealthFill.color = ColDiamondFull;
                                card.HelmetPortrait.color = Color.white;
                                if (card.HelmetRedOverlay.gameObject.activeSelf)
                                    card.HelmetRedOverlay.gameObject.SetActive(false);
                            }

                            SetTextIfChanged(card.HpTxt, ref card.LastHpStr, $"{hpPct}<size=72%>%</size>");
                            card.HpTxt.color = lowUrgent ? new Color(1f, 0.84f, 0.82f, 0.96f) : ColHudWhite;
                            card.NameTxt.color = ColHudSoft;
                            card.ToolTxt.color = ColHudTool;
                        }
                    }

                    card.LastHpPct = hpPct;
                    card.LastDowned = isDowned;

                    var info = GetOrUpdateMateInfo(agent);
                    SetTextIfChanged(card.NameTxt, ref card.LastNameStr, info.UpperName);
                    SetTextIfChanged(card.ToolTxt, ref card.LastToolStr, info.ToolName);

                    cardIdx++;
                }
            }

            for (int j = cardIdx; j < 3; j++)
            {
                if (_squadCards[j].Root.activeSelf)
                    _squadCards[j].Root.SetActive(false);
            }

            // Event-driven zero-lag sentry safety net: ONLY triggers a single FindObjectsOfType
            // when a player's Class Tool transitions to deployed and ActiveSentries missed it!
            ReconcileDeployedSentriesZeroLag();
        }

        private void ReconcileDeployedSentriesZeroLag()
        {
            try
            {
                int deployedCount = 0;
                var localBp = PlayerBackpackManager.LocalBackpack;
                if (localBp != null && localBp.IsDeployed(InventorySlot.GearClass))
                    deployedCount++;

                var agents = PlayerManager.PlayerAgentsInLevel;
                if (agents != null)
                {
                    for (int i = 0; i < agents.Count; i++)
                    {
                        var a = agents[i];
                        if (a == null || a.IsLocallyOwned || a.Owner == null) continue;
                        if (PlayerBackpackManager.TryGetBackpack(a.Owner, out var bp) && bp != null && bp.IsDeployed(InventorySlot.GearClass))
                            deployedCount++;
                    }
                }

                float now = Time.unscaledTime;
                bool countIncreased = deployedCount > _lastDeployedClassCount;
                _lastDeployedClassCount = deployedCount;

                if (deployedCount <= 0) return;

                bool needScan = HudDataBridge.ActiveSentries.Count < deployedCount && (countIncreased || now >= _nextSentryReconcileTime);
                if (!needScan) return;

                _nextSentryReconcileTime = now + 2.5f;
                var allSentries = UnityEngine.Object.FindObjectsOfType<SentryGunInstance>();
                if (allSentries != null)
                {
                    for (int i = 0; i < allSentries.Length; i++)
                    {
                        var sg = allSentries[i];
                        if (sg == null || sg.WasCollected || sg.gameObject == null || !sg.gameObject.activeInHierarchy) continue;
                        if (!HudDataBridge.ActiveSentries.ContainsKey(sg.Pointer))
                            HudDataBridge.RegisterSentry(sg, null);
                    }
                }
            }
            catch { }
        }

        private static string GetDefaultPrisonerTitleCase(int charId)
        {
            return (Mathf.Abs(charId) % 4) switch
            {
                0 => "Woods",
                1 => "Dauda",
                2 => "Hackett",
                _ => "Bishop"
            };
        }

        private static string GetTeammateToolName(PlayerAgent agent)
        {
            try
            {
                if (agent.Owner != null && PlayerBackpackManager.TryGetBackpack(agent.Owner, out var bp) && bp != null)
                {
                    if (bp.TryGetBackpackItem(InventorySlot.GearClass, out var toolItem) && toolItem != null)
                    {
                        string toolName = toolItem.GearIDRange?.PublicGearName;
                        if (string.IsNullOrWhiteSpace(toolName)) toolName = toolItem.Name;
                        if (!string.IsNullOrWhiteSpace(toolName))
                        {
                            toolName = StripRichTextFast(toolName).Trim().ToUpperInvariant();
                            if (toolName.Length > 18) toolName = toolName.Substring(0, 18);
                            return toolName;
                        }
                    }
                }
            }
            catch { }
            return "TOOL";
        }

        private void UpdateLoadoutSlideAnimation(float dt)
        {
            bool stillSliding = false;
            for (int i = 0; i < _fixedLoadoutSlots.Length; i++)
            {
                var ui = _fixedLoadoutSlots[i];
                if (!ui.Root.activeSelf || !ui.InitializedX) continue;
                float diff = Mathf.Abs(ui.CurrentX - ui.TargetX);
                if (diff > 0.35f)
                {
                    ui.CurrentX = Mathf.Lerp(ui.CurrentX, ui.TargetX, dt * 14f);
                    ui.RootRect.anchoredPosition = new Vector2(ui.CurrentX, 74f);
                    stillSliding = true;
                }
                else if (diff > 0.001f)
                {
                    ui.CurrentX = ui.TargetX;
                    ui.RootRect.anchoredPosition = new Vector2(ui.CurrentX, 74f);
                }
            }
            _anyLoadoutSliding = stillSliding;
        }

        private void UpdateLoadoutFadeAlpha()
        {
            bool autoFade = Plugin.CfgAutoFadeInactiveSlots.Value;
            float inactiveAlpha = autoFade ? Mathf.Clamp01(_loadoutRevealTimer / 0.55f) : 1f;
            for (int i = 0; i < _fixedLoadoutSlots.Length; i++)
            {
                var ui = _fixedLoadoutSlots[i];
                if (!ui.Root.activeSelf || ui.Group == null) continue;
                float targetAlpha = ui.LastActive ? 1f : inactiveAlpha;
                if (Mathf.Abs(ui.Group.alpha - targetAlpha) > 0.01f)
                    ui.Group.alpha = targetAlpha;
            }
        }

        private void UpdateAmmoModule(PlayerAgent localPlayer)
        {
            var inv = localPlayer.Inventory;
            var bp = PlayerBackpackManager.LocalBackpack;
            if (inv == null || bp == null || bp.AmmoStorage == null) return;

            var wieldedSlot = inv.WieldedSlot;
            var wieldedItem = inv.WieldedItem;
            bool showAllSlots = Plugin.CfgShowDualAmmo.Value;
            bool autoFade = Plugin.CfgAutoFadeInactiveSlots.Value;

            bool classToolDeployed = false;
            try
            {
                if (bp.IsDeployed(InventorySlot.GearClass))
                {
                    classToolDeployed = true;
                }
                else if (HudDataBridge.ActiveSentries.Count > 0)
                {
                    foreach (var kv in HudDataBridge.ActiveSentries)
                    {
                        var e = kv.Value;
                        if (e != null && e.IsLocal && e.Instance != null && !e.Instance.WasCollected && e.Instance.gameObject.activeInHierarchy)
                        {
                            classToolDeployed = true;
                            break;
                        }
                    }
                }
            }
            catch { }

            // Feature 2: Detect weapon switch or backpack/deploy change -> reveal full row briefly!
            int ownedMask = 0;
            for (int i = 0; i < FixedSlotOrder.Length; i++)
            {
                var s = FixedSlotOrder[i];
                bool has = bp.HasBackpackItem(s);
                if (s == InventorySlot.GearClass && classToolDeployed) has = false;
                if (has) ownedMask |= (1 << i);
            }

            if (wieldedSlot != _lastTrackedWieldedSlot || ownedMask != _lastOwnedSlotMask)
            {
                _lastTrackedWieldedSlot = wieldedSlot;
                _lastOwnedSlotMask = ownedMask;
                _loadoutRevealTimer = Mathf.Max(0.6f, Plugin.CfgInactiveSlotShowDuration.Value);
            }

            bool showInactiveNow = showAllSlots && (!autoFade || _loadoutRevealTimer > 0.01f);
            float inactiveAlpha = (!autoFade) ? 1f : Mathf.Clamp01(_loadoutRevealTimer / 0.55f);

            _visibleSlotsBuf.Clear();
            for (int i = 0; i < FixedSlotOrder.Length; i++)
            {
                var slot = FixedSlotOrder[i];
                bool hasItem = (ownedMask & (1 << i)) != 0;
                bool isActive = (wieldedSlot == slot);
                bool visible = hasItem && (isActive || showInactiveNow);

                var ui = _fixedLoadoutSlots[i];
                if (ui.Root.activeSelf != visible)
                    ui.Root.SetActive(visible);

                if (visible)
                {
                    _visibleSlotsBuf.Add(i);
                    if (ui.Group != null)
                    {
                        float a = isActive ? 1f : inactiveAlpha;
                        if (Mathf.Abs(ui.Group.alpha - a) > 0.01f)
                            ui.Group.alpha = a;
                    }
                }
                else
                {
                    ui.InitializedX = false;
                }
            }

            int count = _visibleSlotsBuf.Count;
            const float tileSpacingX = 150f;
            float now = Time.unscaledTime;

            for (int posIdx = 0; posIdx < count; posIdx++)
            {
                int slotIdx = _visibleSlotsBuf[posIdx];
                var slot = FixedSlotOrder[slotIdx];
                var ui = _fixedLoadoutSlots[slotIdx];
                bool isActive = (wieldedSlot == slot);

                int fromRight = (count - 1) - posIdx;
                // When solo active weapon sits alone (auto-faded), nest cleanly in bottom-right corner (-92f)
                float rightAnchorX = (count == 1) ? -92f : -72f;
                float targetX = rightAnchorX - fromRight * tileSpacingX;
                ui.TargetX = targetX;

                if (!ui.InitializedX)
                {
                    ui.CurrentX = targetX;
                    ui.InitializedX = true;
                    ui.RootRect.anchoredPosition = new Vector2(targetX, 74f);
                }
                else if (Mathf.Abs(ui.CurrentX - targetX) > 0.35f)
                {
                    _anyLoadoutSliding = true;
                }

                // Zero-allocation fast path: only inspect DataBlock/Name strings when ItemID actually changes!
                uint itemId = GetSlotItemIdFast(bp, slot);
                if (ui.LastItemId != itemId)
                {
                    ui.LastItemId = itemId;
                    ui.LastItemKey = BuildSlotItemKey(bp, slot);
                    ui.IconImg.sprite = GetDynamicIconForSlot(slot, ui.LastItemKey);
                    ui.NextNameRefreshTime = 0f;
                    _loadoutRevealTimer = Mathf.Max(_loadoutRevealTimer, Plugin.CfgInactiveSlotShowDuration.Value);
                }

                if (ui.CachedVanillaSlotUI == null || ui.CachedVanillaSlotUI.WasCollected)
                    ui.CachedVanillaSlotUI = TryGetVanillaSlotUI(slot);

                GetSlotStatus(bp, slot, ui.LastItemKey, ui.CachedVanillaSlotUI, isActive ? wieldedItem : null, out string displayText, out bool isEmpty, out bool isLow);
                string formattedAmmo = isEmpty && isActive ? $"<color=#EE5040>{displayText}</color>" : displayText;
                SetTextIfChanged(ui.AmmoTxt, ref ui.LastAmmoStr, formattedAmmo);

                bool visualStateChanged = (ui.LastActive != isActive) || (ui.LastEmpty != isEmpty) || (ui.LastLow != isLow);
                if (visualStateChanged)
                {
                    ui.LastActive = isActive;
                    ui.LastEmpty = isEmpty;
                    ui.LastLow = isLow;

                    if (ui.RibbonObj.activeSelf != isActive) ui.RibbonObj.SetActive(isActive);
                    if (ui.RedWedgeObj.activeSelf != isActive) ui.RedWedgeObj.SetActive(isActive);
                    if (ui.NameObj.activeSelf != isActive) ui.NameObj.SetActive(isActive);

                    if (isActive)
                    {
                        ui.RibbonBg.color = isEmpty
                            ? new Color(0.55f, 0.16f, 0.14f, 0.48f)
                            : isLow
                                ? new Color(0.52f, 0.44f, 0.44f, 0.48f)
                                : new Color(0.46f, 0.50f, 0.53f, 0.44f);

                        ui.RedWedge.color = isEmpty
                            ? new Color(1f, 0.20f, 0.14f, 1f)
                            : new Color(0.98f, 0.34f, 0.16f, 0.96f);

                        ui.AmmoTxt.fontStyle = FontStyles.Bold;
                        ui.AmmoTxt.color = ColHudWhite;
                        ui.IconImg.color = isEmpty ? new Color(0.75f, 0.80f, 0.84f, 0.44f) : Color.white;
                    }
                    else
                    {
                        ui.AmmoTxt.fontStyle = FontStyles.Normal;
                        ui.AmmoTxt.color = isEmpty
                            ? new Color(0.88f, 0.36f, 0.30f, 0.42f)
                            : new Color(0.82f, 0.88f, 0.92f, 0.36f);
                        ui.IconImg.color = new Color(0.82f, 0.88f, 0.92f, 0.24f);
                    }
                }

                if (isActive && (visualStateChanged || now >= ui.NextNameRefreshTime || string.IsNullOrEmpty(ui.LastNameStr)))
                {
                    ui.NextNameRefreshTime = now + 2.0f;
                    SetTextIfChanged(ui.NameTxt, ref ui.LastNameStr, GetSlotWeaponName(bp, slot));
                }
            }
        }

        private static uint GetSlotItemIdFast(PlayerBackpack bp, InventorySlot slot)
        {
            try
            {
                if (bp.TryGetBackpackItem(slot, out var item) && item != null)
                    return item.ItemID;
            }
            catch { }
            return 0;
        }

        private static string BuildSlotItemKey(PlayerBackpack bp, InventorySlot slot)
        {
            try
            {
                if (bp.TryGetBackpackItem(slot, out var item) && item != null)
                {
                    string dbName = item.Instance?.ItemDataBlock?.name ?? string.Empty;
                    string pubName = item.GearIDRange?.PublicGearName ?? string.Empty;
                    string rawName = item.Name ?? string.Empty;
                    return $"{dbName} {pubName} {rawName}".ToUpperInvariant();
                }
            }
            catch { }
            return string.Empty;
        }

        private static PUI_InventoryItem TryGetVanillaSlotUI(InventorySlot slot)
        {
            try
            {
                var slots = GuiManager.Current?.m_playerLayer?.Inventory?.m_inventorySlots;
                if (slots != null && slots.ContainsKey(slot))
                    return slots[slot];
            }
            catch { }
            return null;
        }

        private static bool ContainsAny(string haystack, params string[] needles)
        {
            if (string.IsNullOrEmpty(haystack)) return false;
            for (int i = 0; i < needles.Length; i++)
            {
                if (haystack.IndexOf(needles[i], StringComparison.Ordinal) >= 0)
                    return true;
            }
            return false;
        }

        private static void GetSlotStatus(PlayerBackpack bp, InventorySlot slot, string itemKeyUpper, PUI_InventoryItem invUI, ItemEquippable wieldedItem, out string text, out bool isEmpty, out bool isLow)
        {
            text = "--";
            isEmpty = false;
            isLow = false;
            try
            {
                var storage = bp.AmmoStorage;
                if (slot == InventorySlot.GearStandard || slot == InventorySlot.GearSpecial)
                {
                    AmmoType aType = slot == InventorySlot.GearStandard ? AmmoType.Standard : AmmoType.Special;
                    int clip;
                    int maxClip;
                    int reserve = Mathf.Max(0, storage.GetBulletsInPack(aType));

                    if (wieldedItem != null)
                    {
                        clip = Mathf.Max(0, wieldedItem.GetCurrentClip());
                        maxClip = Mathf.Max(1, wieldedItem.GetMaxClip());
                    }
                    else
                    {
                        GetSlotAmmoSnapshot(bp, slot, aType, out clip, out maxClip, out reserve);
                    }

                    text = $"{clip} / {reserve}";
                    isEmpty = clip <= 0 && reserve <= 0;
                    isLow = !isEmpty && (clip == 0 || (float)clip / maxClip <= 0.25f);
                    return;
                }

                if (slot == InventorySlot.GearClass)
                {
                    // Bio Tracker & infinite class tools -> never show 0% or dummy numbers!
                    bool isInfinite = (invUI != null && invUI.ShowAmmoInfinite)
                        || ContainsAny(itemKeyUpper, "BIOTRACKER", "BIO TRACKER", "OPTRON", "追蹤", "追踪");
                    if (isInfinite)
                    {
                        text = "INF";
                        isEmpty = false;
                        isLow = false;
                        return;
                    }

                    float rel = Mathf.Clamp01(storage.GetBulletsRelInPack(AmmoType.Class));
                    int pct = Mathf.RoundToInt(rel * 100f);

                    // C-Foam Launcher displays percentage (ShowAmmoTotalRel without ShowAmmoPack)
                    bool showPct = (invUI != null && invUI.ShowAmmoTotalRel && !invUI.ShowAmmoPack)
                        || ContainsAny(itemKeyUpper, "GLUE", "FOAM", "泡棉", "泡沫", "膠", "胶");
                    if (showPct)
                    {
                        text = $"{pct}%";
                        isEmpty = pct <= 0;
                        isLow = !isEmpty && pct <= 20;
                        return;
                    }

                    // Sentry Guns & Mine Deployer -> ALWAYS show exact integer count (even 1 or 0!)
                    int bullets = Mathf.Max(0, storage.GetBulletsInPack(AmmoType.Class));
                    text = bullets.ToString();
                    isEmpty = bullets <= 0;
                    isLow = !isEmpty && pct <= 20;
                    return;
                }

                if (slot == InventorySlot.ResourcePack)
                {
                    float rel = Mathf.Clamp01(storage.GetBulletsRelInPack(AmmoType.ResourcePackRel));
                    int pct = Mathf.RoundToInt(rel * 100f);
                    text = $"{pct}%";
                    isEmpty = pct <= 0;
                    isLow = !isEmpty && pct <= 20;
                    return;
                }

                if (slot == InventorySlot.Consumable)
                {
                    // Long Range Flashlight & any infinite-use consumable -> show "INF" (NEVER dummy "x3"!)
                    bool isInfinite = (invUI != null && invUI.ShowAmmoInfinite)
                        || ContainsAny(itemKeyUpper, "FLASHLIGHT", "TORCH", "手電筒", "手电筒");
                    if (isInfinite)
                    {
                        text = "INF";
                        isEmpty = false;
                        isLow = false;
                        return;
                    }

                    // Explosive Tripmines, C-Foam Tripmines, Glowsticks, Grenades, Fog Repellers, Lock Melters, Syringes
                    int uses = Mathf.Max(0, storage.GetBulletsInPack(AmmoType.CurrentConsumable));
                    if (uses <= 0 && invUI != null && invUI.m_ammoTotalAbsVal > 0)
                        uses = invUI.m_ammoTotalAbsVal;

                    text = uses > 0 ? $"x{uses}" : "0";
                    isEmpty = uses <= 0;
                    isLow = false;
                    return;
                }
            }
            catch { }
        }

        private static Sprite GetDynamicIconForSlot(InventorySlot slot, string itemKeyUpper)
        {
            if (slot == InventorySlot.GearStandard)
                return ProceduralSprites.AmmoIconPrimary;

            if (slot == InventorySlot.GearSpecial)
                return ProceduralSprites.AmmoIconSpecial;

            if (slot == InventorySlot.GearClass)
            {
                if (ContainsAny(itemKeyUpper, "MINE", "KRIEGER", "地雷", "絆雷", "绊雷"))
                    return ProceduralSprites.AmmoIconMine;
                if (ContainsAny(itemKeyUpper, "BIO", "TRACKER", "OPTRON", "追蹤", "追踪"))
                    return ProceduralSprites.AmmoIconBioTracker;
                if (ContainsAny(itemKeyUpper, "GLUE", "FOAM", "泡棉", "泡沫", "STALWART"))
                    return ProceduralSprites.AmmoIconCFoam;
                return ProceduralSprites.AmmoIconTool;
            }

            if (slot == InventorySlot.ResourcePack)
            {
                if (ContainsAny(itemKeyUpper, "AMMO", "彈藥", "弹药"))
                    return ProceduralSprites.AmmoIconAmmoPack;
                if (ContainsAny(itemKeyUpper, "TOOL", "工具"))
                    return ProceduralSprites.AmmoIconToolPack;
                if (ContainsAny(itemKeyUpper, "DISINFECT", "消毒", "清潔", "清洁"))
                    return ProceduralSprites.AmmoIconDisinfect;
                return ProceduralSprites.AmmoIconPack;
            }

            if (slot == InventorySlot.Consumable)
            {
                if (ContainsAny(itemKeyUpper, "FLASHLIGHT", "TORCH", "手電筒", "手电筒"))
                    return ProceduralSprites.AmmoIconFlashlight;
                if (ContainsAny(itemKeyUpper, "MINE", "TRIPMINE", "地雷", "絆雷", "绊雷"))
                    return ProceduralSprites.AmmoIconMine;
                if (ContainsAny(itemKeyUpper, "GLOW", "螢光", "荧光"))
                    return ProceduralSprites.AmmoIconGlowstick;
                if (ContainsAny(itemKeyUpper, "MELTER", "LOCK", "熔鎖", "熔锁"))
                    return ProceduralSprites.AmmoIconLockMelter;
                if (ContainsAny(itemKeyUpper, "SYRINGE", "IIX", "LPS", "注射", "針筒", "针筒"))
                    return ProceduralSprites.AmmoIconSyringe;
                if (ContainsAny(itemKeyUpper, "GRENADE", "FOG", "REPELLER", "榴彈", "榴弹", "驅霧", "驱雾"))
                    return ProceduralSprites.AmmoIconGrenade;
                return ProceduralSprites.AmmoIconGrenade;
            }

            return GetIconForSlot(slot);
        }

        private static Sprite GetIconForSlot(InventorySlot slot)
        {
            return slot switch
            {
                InventorySlot.GearStandard => ProceduralSprites.AmmoIconRifle,
                InventorySlot.GearSpecial => ProceduralSprites.AmmoIconSpecial,
                InventorySlot.GearClass => ProceduralSprites.AmmoIconTool,
                InventorySlot.ResourcePack => ProceduralSprites.AmmoIconPack,
                InventorySlot.Consumable => ProceduralSprites.AmmoIconGrenade,
                _ => ProceduralSprites.AmmoIconRifle
            };
        }

        private static string GetSlotWeaponName(PlayerBackpack bp, InventorySlot slot)
        {
            try
            {
                if (bp.TryGetBackpackItem(slot, out var item) && item != null)
                {
                    string name = item.GearIDRange?.PublicGearName;
                    if (string.IsNullOrWhiteSpace(name)) name = item.Name;
                    if (!string.IsNullOrWhiteSpace(name))
                    {
                        name = StripRichTextFast(name).Trim().ToUpperInvariant();
                        if (name.Length > 14) name = name.Substring(0, 14);
                        return name;
                    }
                }
            }
            catch { }
            return "WEAPON";
        }

        private static void GetSlotAmmoSnapshot(PlayerBackpack bp, InventorySlot slot, AmmoType type, out int clip, out int maxClip, out int reserve)
        {
            clip = 0;
            maxClip = 1;
            reserve = 0;
            try
            {
                var storage = bp.AmmoStorage;
                reserve = Mathf.Max(0, storage.GetBulletsInPack(type));
                var slotAmmo = storage.GetInventorySlotAmmo(slot);
                if (slotAmmo != null)
                    maxClip = Mathf.Max(1, slotAmmo.BulletClipSize);
                clip = Mathf.Max(0, Mathf.RoundToInt(storage.GetClipAmmoFromSlot(slot)));
            }
            catch { }
        }

        private void UpdateObjectivePanel(PlayerAgent localPlayer)
        {
            int tierBaseDepth = 2523;
            try
            {
                var expData = RundownManager.GetActiveExpeditionData();
                tierBaseDepth = expData.tier switch
                {
                    eRundownTier.TierA => 1420,
                    eRundownTier.TierB => 2150,
                    eRundownTier.TierC => 2840,
                    eRundownTier.TierD => 3560,
                    eRundownTier.TierE => 4380,
                    _ => 2523
                };
            }
            catch { }

            int depthFt = Mathf.Max(100, tierBaseDepth - Mathf.RoundToInt(localPlayer.Position.y * 3.28084f));
            string rawHeader = string.Empty;
            string rawBody = string.Empty;

            try
            {
                var objUI = GuiManager.Current?.m_playerLayer?.m_wardenObjective;
                if (objUI != null)
                {
                    if (objUI.m_header != null)
                        rawHeader = objUI.m_header.text ?? string.Empty;

                    var list = objUI.m_progressionObjectives;
                    if (list != null && list.Count > 0)
                    {
                        for (int i = 0; i < list.Count; i++)
                        {
                            var item = list[i];
                            if (item != null && item.m_text != null && !string.IsNullOrWhiteSpace(item.m_text.text))
                            {
                                rawBody = item.m_text.text;
                                break;
                            }
                        }
                    }
                    else
                    {
                        rawBody = objUI.GetStyledMainObjective() ?? string.Empty;
                    }
                }
            }
            catch { }

            if (depthFt != _lastObjDepthFt || !string.Equals(rawHeader, _lastRawObjHeader, StringComparison.Ordinal))
            {
                _lastObjDepthFt = depthFt;
                _lastRawObjHeader = rawHeader;
                string headerTitle = "WARDEN OBJECTIVE";
                if (!string.IsNullOrWhiteSpace(rawHeader))
                {
                    string h = StripRichTextFast(rawHeader).Trim().TrimStart('>', ' ');
                    if (!string.IsNullOrWhiteSpace(h)) headerTitle = h.ToUpperInvariant();
                }
                if (headerTitle.Length > 34) headerTitle = headerTitle.Substring(0, 34);
                SetTextIfChanged(_objHeaderTxt, ref _lastObjHeaderTxt, $"> {depthFt} FT - {headerTitle}");
            }

            if (!string.Equals(rawBody, _lastRawObjBody, StringComparison.Ordinal) || string.IsNullOrEmpty(_cachedHighlightedBody))
            {
                _lastRawObjBody = rawBody;
                string bodyText = "Explore the Complex and locate primary objective";
                if (!string.IsNullOrWhiteSpace(rawBody))
                {
                    string b = StripRichTextFast(rawBody).Trim().TrimStart('>', ' ');
                    if (!string.IsNullOrWhiteSpace(b)) bodyText = b;
                }
                if (bodyText.Length > 130) bodyText = bodyText.Substring(0, 127) + "...";

                string highlighted = AmberHighlightRegex.Replace(bodyText, " <color=#FF943D><b>$1</b></color> ");
                _cachedHighlightedBody = $"> {MultiSpaceRegex.Replace(highlighted, " ").Trim()}";
                SetTextIfChanged(_objBodyTxt, ref _lastObjBodyTxt, _cachedHighlightedBody);
            }
        }

        private static string StripRichTextFast(string input)
        {
            if (string.IsNullOrEmpty(input)) return string.Empty;
            if (input.IndexOf('<') < 0 && input.IndexOf('\r') < 0 && input.IndexOf('\n') < 0)
                return input;

            _sbShared.Clear();
            bool inTag = false;
            for (int i = 0; i < input.Length; i++)
            {
                char c = input[i];
                if (c == '<') { inTag = true; continue; }
                if (c == '>') { inTag = false; continue; }
                if (inTag) continue;
                if (c == '\r' || c == '\n') _sbShared.Append(' ');
                else _sbShared.Append(c);
            }
            return _sbShared.ToString();
        }

        // =====================================================================
        // UI HELPER BUILDERS
        // =====================================================================
        private static GameObject CreateUIObject(string name, Transform parent)
        {
            var go = new GameObject(name);
            go.layer = VisorLayer;
            go.transform.SetParent(parent, false);
            go.AddComponent<RectTransform>();
            return go;
        }

        private static void SetLayerRecursive(GameObject go, int layer)
        {
            go.layer = layer;
            var t = go.transform;
            for (int i = 0; i < t.childCount; i++)
                SetLayerRecursive(t.GetChild(i).gameObject, layer);
        }

        private static void StretchFull(GameObject go)
        {
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        private TextMeshProUGUI CreateTMP(string name, Transform parent, string text, float fontSize, FontStyles style, TextAlignmentOptions align, Color color)
        {
            var go = CreateUIObject(name, parent);
            var tmp = go.AddComponent<TextMeshProUGUI>();
            tmp.font = _font;
            tmp.text = text;
            tmp.fontSize = fontSize;
            tmp.fontStyle = style;
            tmp.alignment = align;
            tmp.color = color;
            tmp.raycastTarget = false;
            tmp.enableWordWrapping = false;
            return tmp;
        }
    }
}
