using System.Collections.Generic;
using System.IO;
using DefaultNamespace;
using Oculus.Interaction;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.Serialization;
using Object = UnityEngine.Object;

public class BuilderService : MonoBehaviour {
    [Header("Prefabs")]
    public GameObject ipscTargetPreview;
    public GameObject ipscTargetPrefab;
    public GameObject ipscTargetNoShotPreview;
    public GameObject ipscTargetNoShotPrefab;
    public GameObject uspsaTargetPreview;
    public GameObject uspsaTargetPrefab;
    public GameObject uspsaTargetNoShotPreview;
    public GameObject uspsaTargetNoShotPrefab;
    public GameObject uspsaRightDarkPreview;
    public GameObject uspsaRightDarkPrefab;
    public GameObject uspsaLeftDarkPreview;
    public GameObject uspsaLeftDarkPrefab;
    public GameObject uspsaLeftRightDarkPreview;
    public GameObject uspsaLeftRightDarkPrefab;
    public GameObject barrelPreview;
    public GameObject barrelPrefab;
    public GameObject uspsaMiniPopperPreview;
    public GameObject uspsaMiniPopperPrefab;
    public GameObject uspsaPopperPreview;
    public GameObject uspsaPopperPrefab;
    public GameObject wallPreview;
    public GameObject wallPrefab;
    public GameObject wall4Preview;
    public GameObject wall4Prefab;

    [Header("Inspect (лупа)")]
    public float inspectDistance = 0.8f;      // м от глаз до копии мишени
    public float inspectScale = 1f;           // масштаб копии: 1 = в полный рост
    public float inspectSideAngle = 45f;      // градусы влево от прямого взгляда: 45 = «на 10:30», не перекрывает луч и мишени
    public float inspectHaloSize = 0.112f;     // ширина ореола по контуру, доля от размера копии
    public Material inspectHaloMaterial;      // materials/InspectHalo — полупрозрачный голубой с эмиссией

    [Header("Sounds")]
    public AudioSource metallHitSound;    // sounds/MetallHit — попадание в поппер
    public AudioSource popperFallSound;   // sounds/PopperFall — поппер лёг

    [SerializeField] private Transform readyStagesContainer;
    private string readyStagesFilter = "";   // текст из строки поиска панели Ready stages
    [SerializeField] private Oculus.Interaction.Samples.DropDownGroup categoryDropdown;   // пункты = папки в Resources/PresetStages, плюс All и Custom
    private const string CategoryAll = "All";
    private const string CategoryCustom = "Custom";   // стейджи, сохранённые пользователем (persistentDataPath)
    private string readyStagesCategory = CategoryAll;
    private readonly Dictionary<GameObject, string> readyStageCategories = new Dictionary<GameObject, string>();   // кнопка → категория

    [Header("Stage info")]
    [SerializeField] private GameObject stageInfoPanel;        // панель описания справа от списка стейджей
    [SerializeField] private TMP_Text stageInfoTitle;
    [SerializeField] private TMP_Text stageInfoProcedure;
    [SerializeField] private TMP_Text stageInfoScoring;
    [SerializeField] private TMP_Text stageInfoBriefing;
    [SerializeField] private UnityEngine.UI.Image stageInfoImage;
    [SerializeField] private RectTransform stageInfoCanvas;            // CanvasRoot панели, pivot в левом верхнем углу — растёт вниз и вправо
    [SerializeField] private RectTransform stageInfoProcedureHeader;
    [SerializeField] private RectTransform stageInfoScoringHeader;
    [SerializeField] private RectTransform stageInfoBriefingHeader;
    [SerializeField] private RectTransform stageInfoLowerLimit;         // главное меню: ниже его верха панель не опускается
    // px раскладки панели Stage info: отступы, высота подзаголовка, ширина текстовой колонки, предел ширины картинки
    private const float InfoTop = 60f, InfoPad = 24f, InfoHeader = 24f, InfoGap = 16f, InfoTextWidth = 582f, InfoPictureMax = 620f;
    [SerializeField] private Transform stageRoot;
    
    [SerializeField] private GameObject deleteConfirmDialog;
    private string stageToDelete;
    
    public GameObject loadStageButtonPrefub;

    [SerializeField] private RayInteractor rightRayInteractor;
    [SerializeField] private RayInteractor leftRayInteractor;

    [SerializeField] private Material shootingZoneMaterial;
    [SerializeField] private GameObject zoneHintMessage;   // тот же текстовый объект, что reset_floor_message

    private CompetitionModeService competitionModeService;
    private readonly List<GameObject> установленныеМишени = new List<GameObject>();
    public readonly List<GameObject> пробоины = new List<GameObject>();

    private const float SnapRadius   = 0.15f;   // 15 см — магнит к уже поставленной точке
    private const float LineWidth    = 0.05f;   // 5 см
    private const float FloorOffset  = 0.005f;  // против z-fighting с полом
    private const float ZonePickThreshold = 0.12f;  // радиус попадания лучом по линии в режиме Remove

    private readonly List<GameObject> зоныСтрельбы = new List<GameObject>();
    private readonly List<GameObject> стартовыеМетки = new List<GameObject>();   // крестики под ноги готового стейджа
    private List<Vector3> currentStartMarks;                                     // чтобы сохранить их вместе со стейджем
    private readonly List<Vector3> zonePoints = new List<Vector3>(); // world-space пока рисуем
    private GameObject currentZone;        // активная рисуемая
    private LineRenderer zoneLine;          // зафиксированные сегменты
    private LineRenderer zonePreviewLine;   // от последней точки к курсору
    private bool inZoneMode;
    private bool zoneTriggerPressed;

    private GameObject hoveredZone;        // зона под лучом в режиме Remove
    private int hoveredEdge = -1;          // индекс наведённого ребра в hoveredZone
    private LineRenderer edgeHighlight;    // подсветка наведённого ребра

    private const float RepeatDelay    = 0.4f;   // задержка перед авто-повтором удержания стика
    private const float RepeatInterval = 0.05f;  // интервал авто-повтора
    private OVRInput.Button repeatButton = OVRInput.Button.None;
    private float nextRepeatTime;

    private FloorScript floorScript;
    private MenuController menuController;
    private GameObject inspectClone;      // увеличенная копия выбранной мишени перед глазами (режим Inspect)
    private GameObject inspectHovered;    // бумажная мишень под лучом в режиме Inspect
    private static readonly Color InspectHighlightColor = new Color(0.4f, 0.75f, 1f, 1f);
    private static readonly Color InspectRayColor = new Color(0.25f, 0.55f, 1f, 1f);   // луч в режиме Inspect
    private bool inspectActive;                // режим Inspect включён: луч перекрашен, подсказка показана
    private StateEnum hintState = StateEnum.Idle;   // режим, для которого сейчас горит подсказка в hintText
    private string hintShownText;
    private RayInteractorRayVisual rayVisual;  // визуал правого луча (Meta); HoverColor = его обычный цвет
    private Color rayNormalColor;
    private GameObject currentPreview;
    private List<ObjectData> objectDataList = new List<ObjectData>();
    private bool triggerPressed;
    private OVRInput.Controller rayController = OVRInput.Controller.RTouch;   // чей луч ставит объекты и стейдж: рука, нажавшая курок последней
    private bool rayTriggerDown;                                              // курок этой руки нажат в этом кадре
    private Transform cameraRig;                                              // руки и пистолет: их коллайдеры лучу не мешают
    private GameObject hoveredObject;
    private Dictionary<string, GameObject> prefabMap;
    public GameObject saveStageDialog;
    
    [SerializeField] private TMP_InputField nameField;

    void Start() {
        cameraRig = Camera.main.transform.root;
        competitionModeService = GetComponent<CompetitionModeService>();
        floorScript = GetComponent<FloorScript>();
        menuController = GetComponent<MenuController>();
        prefabMap = new Dictionary<string, GameObject> {
            { ipscTargetPrefab.name,      ipscTargetPrefab      },
            { ipscTargetNoShotPrefab.name, ipscTargetNoShotPrefab },
            { uspsaTargetPrefab.name,      uspsaTargetPrefab      },
            { uspsaTargetNoShotPrefab.name, uspsaTargetNoShotPrefab },
            { uspsaRightDarkPrefab.name,     uspsaRightDarkPrefab     },
            { uspsaLeftDarkPrefab.name,      uspsaLeftDarkPrefab      },
            { uspsaLeftRightDarkPrefab.name, uspsaLeftRightDarkPrefab },
            { barrelPrefab.name,           barrelPrefab           },
            { uspsaMiniPopperPrefab.name,  uspsaMiniPopperPrefab  },
            { uspsaPopperPrefab.name,      uspsaPopperPrefab      },
            { wallPrefab.name,             wallPrefab             },
            { wall4Prefab.name,            wall4Prefab            },
        };
    }
    
    private void OnDisable() {
        competitionModeService.stateEnum = StateEnum.Idle;
    }
    
    public void cancelSaveStage() {
        nameField.text = "";
        saveStageDialog.SetActive(false);
    }

    // сдвинуть весь стейдж по высоте (объекты и линии — дети stageRoot, едут вместе)
    public void ShiftByFloorDelta(float deltaY) {
        stageRoot.position += Vector3.up * deltaY;
    }

    void Update() {
        // выход из режима рисования — до проверки isShootMode, иначе при старте стейджа зона «зависает»
        if (inZoneMode && competitionModeService.stateEnum != StateEnum.DrawShootingZone) exitZoneMode();
        // вышли из лупы любым путём (другой режим, закрытие меню, старт стейджа) — копия и подсветка исчезают
        if (competitionModeService.stateEnum != StateEnum.Inspect) clearInspect();
        if (hintState != StateEnum.Idle && hintState != competitionModeService.stateEnum) hideModeHint();   // режим сменился
        clampRayToFirstHit(rightRayInteractor);
        clampRayToFirstHit(leftRayInteractor);

        if (competitionModeService.isShootMode()) return;
        updateRayController();

        // идёт калибровка пола: курок подтверждает уровень пола, а не ставит объект.
        // Превью прячем, а triggerPressed взводим, чтобы то же нажатие после подтверждения не поставило объект
        if (floorScript != null && floorScript.IsCalibrating) {
            clearPreview();
            triggerPressed = true;
            zoneTriggerPressed = true;   // то же для рисования зоны
            return;
        }

        if (competitionModeService.stateEnum == StateEnum.IPSC_target) {
            buildWith(ipscTargetPreview, ipscTargetPrefab);
        } else if (competitionModeService.stateEnum == StateEnum.IPSC_noshot) {
            buildWith(ipscTargetNoShotPreview, ipscTargetNoShotPrefab);
        } else if (competitionModeService.stateEnum == StateEnum.USPSA_target) {
            buildWith(uspsaTargetPreview, uspsaTargetPrefab);
        } else if (competitionModeService.stateEnum == StateEnum.USPSA_noshot) {
            buildWith(uspsaTargetNoShotPreview, uspsaTargetNoShotPrefab);
        } else if (competitionModeService.stateEnum == StateEnum.USPSA_rightDark) {
            buildWith(uspsaRightDarkPreview, uspsaRightDarkPrefab);
        } else if (competitionModeService.stateEnum == StateEnum.USPSA_leftDark) {
            buildWith(uspsaLeftDarkPreview, uspsaLeftDarkPrefab);
        } else if (competitionModeService.stateEnum == StateEnum.USPSA_leftRightDark) {
            buildWith(uspsaLeftRightDarkPreview, uspsaLeftRightDarkPrefab);
        } else if (competitionModeService.stateEnum == StateEnum.Barrel) {
            buildWith(barrelPreview, barrelPrefab);
        } else if (competitionModeService.stateEnum == StateEnum.USPSAMiniPopper) {
            buildWith(uspsaMiniPopperPreview, uspsaMiniPopperPrefab);
        } else if (competitionModeService.stateEnum == StateEnum.USPSAPopper) {
            buildWith(uspsaPopperPreview, uspsaPopperPrefab);
        } else if (competitionModeService.stateEnum == StateEnum.Wall) {
            buildWith(wallPreview, wallPrefab);
        } else if (competitionModeService.stateEnum == StateEnum.Wall4) {
            buildWith(wall4Preview, wall4Prefab);
        } else if (competitionModeService.stateEnum == StateEnum.Inspect) {
            inspectTargets();
        } else if (competitionModeService.stateEnum == StateEnum.Remove) {
            showModeHint(StateEnum.Remove, "Click to remove object\nClick Y to exit remove mode");
            if (OVRInput.GetDown(OVRInput.Button.Two, OVRInput.Controller.LTouch)) {   // Y на левом — выход, как в лупе
                menuController.setTileToggle("RemoveObject", false);
                competitionModeService.stateEnum = StateEnum.Idle;
                return;
            }
            updateRemoveHighlight();
            tryRemoveHovered();
        } else if (competitionModeService.stateEnum == StateEnum.MoveStage) {
            moveStage();
        } else if (competitionModeService.stateEnum == StateEnum.DrawShootingZone) {
            drawShootingZone();
        } else {
            clearHoverHighlight();
        }
    }

    /// <summary>Луч руки, которой сейчас ставят объекты.</summary>
    private RayInteractor rayInteractor => rayController == OVRInput.Controller.LTouch ? leftRayInteractor : rightRayInteractor;

    /// <summary>
    /// Курок другой руки переводит расстановку на её луч. Само это нажатие ничего не ставит, ставит следующее.
    /// </summary>
    private void updateRayController() {
        var otherController = rayController == OVRInput.Controller.RTouch ? OVRInput.Controller.LTouch : OVRInput.Controller.RTouch;
        rayTriggerDown = OVRInput.GetDown(OVRInput.Button.PrimaryIndexTrigger, rayController);
        if (!OVRInput.GetDown(OVRInput.Button.PrimaryIndexTrigger, otherController)) return;
        rayController = otherController;
        rayTriggerDown = false;
    }

    /// <summary>Длина луча контроллера по умолчанию, м (совпадает с настройкой RayInteractor в сцене).</summary>
    private const float DefaultRayLength = 5f;

    /// <summary>
    /// Заканчивает луч контроллера на первом объекте, в который он упёрся: установленная мишень или стена,
    /// копия мишени в режиме Inspect. За такой объект луч не проходит и меню позади него не достаёт.
    /// Меню и его ручка — интерактивные объекты Meta, на них луч останавливает сам RayInteractor.
    /// Остальные коллайдеры сцены (пол, комната, риг, невидимые боксы) на длину луча не влияют. Вызывать каждый кадр.
    /// </summary>
    private void clampRayToFirstHit(RayInteractor interactor) {
        if (interactor == null || !interactor.isActiveAndEnabled) return;
        if (rayVisual == null) rayVisual = rightRayInteractor.GetComponentInChildren<RayInteractorRayVisual>(true);
        float margin = (rayVisual != null ? rayVisual.RayVisualEndOffset : 0f) + 0.005f;   // визуал короче луча на этот отступ
        float len = DefaultRayLength;
        foreach (RaycastHit h in Physics.RaycastAll(interactor.Ray, DefaultRayLength))
            if (stopsRay(h.collider.transform)) len = Mathf.Min(len, h.distance + margin);
        interactor.MaxRayLength = len;
    }

    /// <summary>Объекты, на которых луч должен заканчиваться: объекты стейджа и копия Inspect.</summary>
    private bool stopsRay(Transform t) {
        return findPlacedObject(t) != null || (inspectClone != null && t.IsChildOf(inspectClone.transform));
    }

    private void buildWith(GameObject preview, GameObject prefab) {
        setUpObject(preview, prefab);
        competitionModeService.hideCommandsText();
    }

    public void clearPreview() {
        if (!currentPreview) return;
        currentPreview.SetActive(false);
        Destroy(currentPreview);
        currentPreview = null;
    }

    private void setUpObject(GameObject preview, GameObject prefab) {
        if (rayInteractor.State != InteractorState.Normal) {
            clearPreview();
            return;
        }

        if (!currentPreview) currentPreview = Instantiate(preview);
        if (currentPreview && !currentPreview.activeSelf)
            currentPreview.SetActive(true);

        Ray ray = rayInteractor.Ray;

        if (tryRaycastIgnoringRig(ray, false, out RaycastHit hit)) {
            placeToSurface(currentPreview, hit);

            if (competitionModeService.stateEnum == StateEnum.Wall || competitionModeService.stateEnum == StateEnum.Wall4) {
                if (ThumbstickStep(OVRInput.Button.PrimaryThumbstickLeft)) rotateLeft();
                if (ThumbstickStep(OVRInput.Button.PrimaryThumbstickRight)) rotateRight();
            } else {
                Vector3 cameraPosition = Camera.main.transform.position;
                currentPreview.transform.LookAt(new Vector3(
                    cameraPosition.x, currentPreview.transform.position.y, cameraPosition.z));
            }

            if (OVRInput.Get(OVRInput.Axis1D.PrimaryIndexTrigger, rayController) == 0 || Keyboard.current.spaceKey.wasPressedThisFrame)
                triggerPressed = false;

            bool overUI = rayInteractor.State != InteractorState.Normal;
            if (!triggerPressed && !overUI &&
                (Keyboard.current.spaceKey.wasPressedThisFrame || rayTriggerDown))
                placeATarget(currentPreview, prefab);
        }

        if (OVRInput.Get(OVRInput.RawAxis1D.RHandTrigger) > 0.5) SaveObjects();
        if (OVRInput.GetDown(OVRInput.Button.Two, OVRInput.Controller.RTouch)) RemoveAllObjects();
    }

    private void updateRemoveHighlight() {
        Ray ray = rayInteractor.Ray;
        GameObject newObj = null;          // мишень/бочка/стена
        GameObject newZone = null;         // зона-линия
        int newEdge = -1;                  // наведённое ребро
        float bestRayDist = float.PositiveInfinity;

        // обычные объекты — по коллайдерам; RaycastAll, чтобы невидимые коллайдеры
        // (бокс на руке, коллайдер меню, пробоины) не блокировали выделение
        foreach (var h in Physics.RaycastAll(ray, 50f)) {
            if (h.distance >= bestRayDist) continue;
            GameObject owner = findPlacedObject(h.collider.transform);
            if (owner != null) { newObj = owner; bestRayDist = h.distance; }
        }

        // рёбра линий — без коллайдеров, расстояние от луча до сегментов (только в режиме Remove)
        foreach (var zone in зоныСтрельбы) {
            var lr = zone.GetComponent<LineRenderer>();
            for (int i = 0; i < lr.positionCount - 1; i++) {
                Vector3 a = zone.transform.TransformPoint(lr.GetPosition(i));
                Vector3 b = zone.transform.TransformPoint(lr.GetPosition(i + 1));
                if (DistanceRayToSegment(ray, a, b, out float rayDist) <= ZonePickThreshold && rayDist < bestRayDist) {
                    bestRayDist = rayDist;
                    newObj = null;          // ребро ближе обычного объекта
                    newZone = zone;
                    newEdge = i;
                }
            }
        }

        if (newObj == hoveredObject && newZone == hoveredZone && newEdge == hoveredEdge) return;

        if (hoveredObject != null) setHighlight(hoveredObject, false);
        hideEdgeHighlight();

        hoveredObject = newObj;
        hoveredZone = newZone;
        hoveredEdge = newEdge;

        if (hoveredObject != null) setHighlight(hoveredObject, true);
        if (hoveredZone != null) showEdgeHighlight(hoveredZone, hoveredEdge);
    }

    // поднимаемся по родителям, пока не найдём установленный объект (коллайдер мог быть у ребёнка)
    private GameObject findPlacedObject(Transform t) {
        while (t != null) {
            foreach (var obj in установленныеМишени)
                if (t.gameObject == obj) return obj;
            t = t.parent;
        }
        return null;
    }

    private void tryRemoveHovered() {
        if (!rayTriggerDown) return;

        if (hoveredObject != null) {
            установленныеМишени.Remove(hoveredObject);
            Destroy(hoveredObject);
            hoveredObject = null;
        } else if (hoveredZone != null && hoveredEdge >= 0) {
            removeEdge(hoveredZone, hoveredEdge);
            hoveredZone = null;
            hoveredEdge = -1;
            hideEdgeHighlight();
        }
    }

    // ---- режим «лупа»: навёл луч на бумажную мишень, нажал курок — её копия с пробоинами висит перед глазами ----
    private bool isPaperTarget(GameObject obj) {
        string n = obj.name;
        return n.StartsWith(ipscTargetPrefab.name) || n.StartsWith(ipscTargetNoShotPrefab.name) ||
               n.StartsWith(uspsaTargetPrefab.name) || n.StartsWith(uspsaTargetNoShotPrefab.name) ||
               n.StartsWith(uspsaRightDarkPrefab.name) || n.StartsWith(uspsaLeftDarkPrefab.name) ||
               n.StartsWith(uspsaLeftRightDarkPrefab.name);
    }

    private void inspectTargets() {
        if (!inspectActive) enterInspect();

        // Y на левом контроллере (Button.Two, LTouch) — та же кнопка, что стирает пробоины: здесь выключает лупу
        if (OVRInput.GetDown(OVRInput.Button.Two, OVRInput.Controller.LTouch)) {
            menuController.setTileToggle("Inspect", false);
            competitionModeService.stateEnum = StateEnum.Idle;
            return;
        }

        bool overUI = rayInteractor.State != InteractorState.Normal;
        bool overClone = false;   // луч на самой копии — клик её убирает
        GameObject newHovered = null;
        if (!overUI) {
            float best = float.PositiveInfinity;
            // RaycastAll: стены и невидимые коллайдеры не мешают выбрать мишень за ними
            foreach (var h in Physics.RaycastAll(rayInteractor.Ray, 50f)) {
                if (h.distance >= best) continue;
                if (inspectClone != null && h.collider.transform.IsChildOf(inspectClone.transform)) {
                    overClone = true; newHovered = null; best = h.distance;
                    continue;
                }
                GameObject owner = findPlacedObject(h.collider.transform);
                if (owner != null && isPaperTarget(owner)) { newHovered = owner; overClone = false; best = h.distance; }
            }
        }

        if (newHovered != inspectHovered) {
            if (inspectHovered != null) setHighlight(inspectHovered, false);
            inspectHovered = newHovered;
            if (inspectHovered != null) setHighlight(inspectHovered, true, InspectHighlightColor);
        }

        // копия меняется только по курку — случайное сползание луча на соседнюю мишень ничего не переключает;
        // курок по самой копии убирает её, режим при этом остаётся
        bool triggerDown = Keyboard.current.spaceKey.wasPressedThisFrame || rayTriggerDown;
        if (!overUI && triggerDown) {
            if (overClone) clearInspectClone();
            else if (inspectHovered != null) showInspectClone(inspectHovered);
        }
    }

    private void showInspectClone(GameObject original) {
        clearInspectClone();
        inspectClone = Instantiate(original);   // вместе с пробоинами — они дети коллайдера мишени
        inspectClone.name = "InspectClone";
        setHighlight(inspectClone, false);
        // коллайдеры оставляем: по ним луч узнаёт клик по копии; пуль в этом режиме нет — при открытом меню пистолет скрыт

        Transform cam = Camera.main.transform;
        Vector3 forward = new Vector3(cam.forward.x, 0f, cam.forward.z).normalized;
        Vector3 dir = Quaternion.AngleAxis(-inspectSideAngle, Vector3.up) * forward;   // минус — влево
        Vector3 anchor = cam.position + dir * inspectDistance;

        inspectClone.transform.localScale *= inspectScale;
        anchor.y = original.transform.position.y;   // копия стоит на земле, на том же уровне, что и оригинал
        inspectClone.transform.position = anchor;
        inspectClone.transform.LookAt(new Vector3(cam.position.x, anchor.y, cam.position.z));   // лицом к игроку, как при расстановке
        addInspectHalo(inspectClone);
    }

    // ореол по контуру: полупрозрачная увеличенная копия меша чуть позади образца —
    // за самой мишенью её не видно, наружу выступает только светящийся край
    private void addInspectHalo(GameObject clone) {
        if (inspectHaloMaterial == null) return;
        Vector3 center = clone.transform.TransformPoint(localBounds(clone).center);
        int holeLayer = LayerMask.NameToLayer("hole");

        var pivot = new GameObject("InspectHalo");
        pivot.transform.SetPositionAndRotation(center, clone.transform.rotation);
        pivot.transform.SetParent(clone.transform, true);

        foreach (var src in clone.GetComponentsInChildren<MeshRenderer>()) {
            if (src.gameObject.layer == holeLayer) continue;   // пробоины в ореол не входят
            var mf = src.GetComponent<MeshFilter>();
            if (mf == null || mf.sharedMesh == null) continue;
            var shell = new GameObject("shell");
            shell.transform.SetPositionAndRotation(src.transform.position, src.transform.rotation);
            shell.transform.localScale = src.transform.lossyScale;
            shell.transform.SetParent(pivot.transform, true);
            shell.AddComponent<MeshFilter>().sharedMesh = mf.sharedMesh;
            var mr = shell.AddComponent<MeshRenderer>();
            mr.sharedMaterial = inspectHaloMaterial;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        pivot.transform.localScale = Vector3.one * (1f + inspectHaloSize);   // раздуваем вокруг центра
        pivot.transform.localPosition += Vector3.back * 0.004f;   // +Z копии смотрит на игрока → back = за мишень
    }

    // границы всех мешей объекта в его собственных локальных координатах (в отличие от Renderer.bounds — world AABB)
    private static Bounds localBounds(GameObject root) {
        Transform rt = root.transform;
        bool has = false;
        Bounds b = new Bounds();
        foreach (var mf in root.GetComponentsInChildren<MeshFilter>()) {
            if (mf.sharedMesh == null) continue;
            Bounds mb = mf.sharedMesh.bounds;
            for (int i = 0; i < 8; i++) {
                Vector3 c = new Vector3((i & 1) == 0 ? mb.min.x : mb.max.x,
                                        (i & 2) == 0 ? mb.min.y : mb.max.y,
                                        (i & 4) == 0 ? mb.min.z : mb.max.z);
                Vector3 l = rt.InverseTransformPoint(mf.transform.TransformPoint(c));
                if (!has) { b = new Bounds(l, Vector3.zero); has = true; } else b.Encapsulate(l);
            }
        }
        return b;
    }

    private void clearInspectClone() {
        if (inspectClone != null) { Destroy(inspectClone); inspectClone = null; }
    }

    // вход в лупу: луч синий сразу, по центру подсказка (то же поле hintText, что и команды стейджа)
    private void enterInspect() {
        inspectActive = true;
        if (rayVisual == null) rayVisual = rightRayInteractor.GetComponentInChildren<RayInteractorRayVisual>(true);
        if (rayVisual != null) {
            rayNormalColor = rayVisual.HoverColor;
            rayVisual.HoverColor = InspectRayColor;
        }
        showModeHint(StateEnum.Inspect, "Click on target to inspect\nClick Y to exit inspect mode");
    }

    private void clearInspect() {
        clearInspectClone();
        if (inspectHovered != null) { setHighlight(inspectHovered, false); inspectHovered = null; }
        if (!inspectActive) return;
        inspectActive = false;
        if (rayVisual != null) rayVisual.HoverColor = rayNormalColor;
        hideModeHint();
    }

    // подсказка режима по центру — то же поле hintText, что и команды стейджа; показываем один раз на вход в режим
    private void showModeHint(StateEnum state, string text) {
        if (hintState == state) return;
        hintState = state;
        hintShownText = text;
        competitionModeService.hideCommandsText();
        competitionModeService.hintText.text = text;
        competitionModeService.hintText.gameObject.SetActive(true);
    }

    private void hideModeHint() {
        if (hintState == StateEnum.Idle) return;
        hintState = StateEnum.Idle;
        // гасим только свою подсказку: если стейдж уже успел написать своё — не трогаем
        if (competitionModeService.hintText.text == hintShownText)
            competitionModeService.hintText.gameObject.SetActive(false);
    }

    private void clearHoverHighlight() {
        if (hoveredObject != null) { setHighlight(hoveredObject, false); hoveredObject = null; }
        if (hoveredZone != null) { hideEdgeHighlight(); hoveredZone = null; hoveredEdge = -1; }
    }

    private void showEdgeHighlight(GameObject zone, int edge) {
        var lr = zone.GetComponent<LineRenderer>();
        Vector3 a = zone.transform.TransformPoint(lr.GetPosition(edge));
        Vector3 b = zone.transform.TransformPoint(lr.GetPosition(edge + 1));

        if (edgeHighlight == null) {
            var go = new GameObject("EdgeRemoveHighlight");
            edgeHighlight = go.AddComponent<LineRenderer>();
            edgeHighlight.material = shootingZoneMaterial;
            edgeHighlight.startWidth = LineWidth * 2.5f;
            edgeHighlight.endWidth = LineWidth * 2.5f;
            edgeHighlight.useWorldSpace = true;
            edgeHighlight.positionCount = 2;
        }
        edgeHighlight.SetPosition(0, a + Vector3.up * 0.004f);   // чуть выше линии, чтобы было видно поверх
        edgeHighlight.SetPosition(1, b + Vector3.up * 0.004f);
        edgeHighlight.enabled = true;
    }

    private void hideEdgeHighlight() {
        if (edgeHighlight != null) edgeHighlight.enabled = false;
    }

    // удаляем одно ребро: полилиния делится на части [p0..p_edge] и [p_edge+1..pN]
    private void removeEdge(GameObject zone, int edge) {
        var lr = zone.GetComponent<LineRenderer>();
        int n = lr.positionCount;
        var pts = new List<Vector3>(n);
        for (int i = 0; i < n; i++) pts.Add(lr.GetPosition(i));   // локальные

        var left = pts.GetRange(0, edge + 1);
        var right = pts.GetRange(edge + 1, n - edge - 1);

        if (left.Count >= 2) {
            lr.positionCount = left.Count;
            for (int i = 0; i < left.Count; i++) lr.SetPosition(i, left[i]);
        } else {
            зоныСтрельбы.Remove(zone);
            Destroy(zone);
        }

        if (right.Count >= 2) {
            // переводим в систему stageRoot через мир (локальный трансформ зоны может быть не единичным после сохранения)
            var rightLocal = new List<Vector3>(right.Count);
            foreach (var p in right)
                rightLocal.Add(stageRoot.InverseTransformPoint(zone.transform.TransformPoint(p)));
            spawnZoneFromLocalPoints(rightLocal);
        }
    }

    private GameObject spawnZoneFromLocalPoints(List<Vector3> localPoints) {
        GameObject zone = new GameObject("ShootingZone");
        zone.transform.SetParent(stageRoot, false);
        zone.AddComponent<ShootingZoneMarker>();

        var lr = zone.AddComponent<LineRenderer>();
        configureZoneLine(lr);
        lr.useWorldSpace = false;
        lr.loop = false;
        lr.positionCount = localPoints.Count;
        for (int i = 0; i < localPoints.Count; i++) lr.SetPosition(i, localPoints[i]);

        зоныСтрельбы.Add(zone);
        return zone;
    }

    // кратчайшее расстояние от луча до отрезка [a,b]; rayDist — дистанция вдоль луча до точки сближения
    private static float DistanceRayToSegment(Ray ray, Vector3 a, Vector3 b, out float rayDist) {
        Vector3 d1 = ray.direction;
        Vector3 d2 = b - a;
        Vector3 r = ray.origin - a;
        float aa = Vector3.Dot(d1, d1);
        float bb = Vector3.Dot(d1, d2);
        float cc = Vector3.Dot(d2, d2);
        float dd = Vector3.Dot(d1, r);
        float ee = Vector3.Dot(d2, r);
        float denom = aa * cc - bb * bb;

        float t = denom < 1e-6f ? 0f : Mathf.Clamp01((aa * ee - bb * dd) / denom);
        float s = Mathf.Max(0f, (bb * t - dd) / aa);

        Vector3 pRay = ray.origin + d1 * s;
        Vector3 pSeg = a + d2 * t;
        rayDist = s;
        return Vector3.Distance(pRay, pSeg);
    }

    public void showSaveDialog() {
        saveStageDialog.SetActive(true);
    } 

    public void SaveObjects() {
        string fileName = nameField.text.Trim();
        if (string.IsNullOrEmpty(fileName)) return;

        string path = Path.Combine(Application.persistentDataPath, fileName + ".json");
        if (File.Exists(path)) {
            Debug.LogWarning($"Файл '{fileName}' уже существует");
            // TODO: показать пользователю предупреждение
            return;
        }

        saveStageDialog.SetActive(false);

        // отвязываем от stageRoot, чтобы их world-позиции не сдвинулись при движении stageRoot
        foreach (var obj in установленныеМишени)
            obj.transform.SetParent(null);
        foreach (var zone in зоныСтрельбы)
            zone.transform.SetParent(null);

        PlaceStageRootInFrontOfPlayer();

        objectDataList.Clear();
        foreach (GameObject obj in установленныеМишени) {
            Vector3 localPos = stageRoot.InverseTransformPoint(obj.transform.position);
            Quaternion localRot = Quaternion.Inverse(stageRoot.rotation) * obj.transform.rotation;
            objectDataList.Add(new ObjectData(obj.name, localPos, localRot));
        }

        // возвращаем обратно под stageRoot
        foreach (var obj in установленныеМишени)
            obj.transform.SetParent(stageRoot);
        foreach (var zone in зоныСтрельбы)
            zone.transform.SetParent(stageRoot);
        ObjectDataList wrapper = new ObjectDataList {
            objectDataList = objectDataList,
            shootingZones = CollectShootingZones(),
            startMarks = currentStartMarks
        };
        File.WriteAllText(path, JsonUtility.ToJson(wrapper));
        PopulateReadyStagesMenu();
        nameField.text = "";
    }

    public void RemoveAllObjects() {
        foreach (GameObject obj in установленныеМишени)
            Destroy(obj);
        установленныеМишени.Clear();

        foreach (GameObject zone in зоныСтрельбы)
            Destroy(zone);
        зоныСтрельбы.Clear();
        if (currentZone != null) { Destroy(currentZone); currentZone = null; zoneLine = null; }
        inZoneMode = false;
        clearInspectClone();   // копия могла остаться от только что удалённой мишени
        clearStartMarks();

        clearHoles();
    }

    public void clearHoles() {
        foreach (GameObject пробоина in пробоины)
            Destroy(пробоина);
        пробоины.Clear();

        foreach (GameObject мишень in установленныеМишени)
            мишень.GetComponentInChildren<TargetScript>()?.resetTarget();   // поднимаем упавшие попперы

        // магазины, валяющиеся на полу (выброшенный магазин отвязан от родителя), — тоже мусор прогона
        foreach (MagazineScript mag in FindObjectsByType<MagazineScript>(FindObjectsSortMode.None))
            if (mag.transform.parent == null) Destroy(mag.gameObject);
    }
    
    public void PopulateReadyStagesMenu() {
        // очистить старые кнопки
        foreach (Transform child in readyStagesContainer) {
            Destroy(child.gameObject);
        }
        readyStageCategories.Clear();
        if (stageInfoPanel != null) stageInfoPanel.SetActive(false);   // кнопки пересозданы отжатыми — описание тоже прячем

        HashSet<string> userStageNames = new HashSet<string>();

        string[] files = Directory.GetFiles(Application.persistentDataPath, "*.json");
        foreach (string file in files) {
            string stageName = Path.GetFileNameWithoutExtension(file);
            userStageNames.Add(stageName);
            AddStageButton(stageName, CategoryCustom, CategoryCustom);
        }

        foreach (string category in presetCategories())
            foreach (TextAsset preset in Resources.LoadAll<TextAsset>("PresetStages/" + category)) {
                if (userStageNames.Contains(preset.name)) continue;
                StageInfoData info = JsonUtility.FromJson<ObjectDataList>(preset.text).info;
                string subtitle = info != null && !string.IsNullOrEmpty(info.code) ? info.code : category;
                AddStageButton(preset.name, category, subtitle);
            }
    }

    /// <summary>Категории пресетов — названия пунктов дропдауна кроме All и Custom; каждая = папка в Resources/PresetStages.</summary>
    private IEnumerable<string> presetCategories() {
        foreach (UnityEngine.UI.Toggle option in categoryDropdown.GetComponentsInChildren<UnityEngine.UI.Toggle>(true)) {
            if (option.group == null || !option.gameObject.activeSelf) continue;   // заголовок дропдауна и выключенные пункты
            string title = optionTitle(option);
            if (title != CategoryAll && title != CategoryCustom) yield return title;
        }
    }

    private static string optionTitle(UnityEngine.UI.Toggle option) {
        foreach (TMP_Text text in option.GetComponentsInChildren<TMP_Text>(true))
            if (text.gameObject.name == "Title") return text.text.Trim();
        return "";
    }

    /// <summary>Кнопка стейджа отжата: панель описания прячется, а ещё не установленный стейдж (летает на луче) убирается.</summary>
    private void cancelStageSelection() {
        if (stageInfoPanel != null) stageInfoPanel.SetActive(false);
        if (competitionModeService.stateEnum != StateEnum.MoveStage) return;
        RemoveAllObjects();
        competitionModeService.stateEnum = StateEnum.Idle;
    }

    /// <summary>Панель описания стейджа: картинка, процедура, скоринг и полный брифинг из JSON пресета; без описания панель скрыта.</summary>
    private void showStageInfo(string stageName, StageInfoData info) {
        if (stageInfoPanel == null) return;
        bool hasInfo = info != null && (!string.IsNullOrEmpty(info.procedure) || !string.IsNullOrEmpty(info.briefing));
        stageInfoPanel.SetActive(hasInfo);
        if (!hasInfo) return;
        stageInfoTitle.text = string.IsNullOrEmpty(info.code) ? stageName : info.code + "   " + stageName;
        stageInfoProcedure.text = boldCaps(info.procedure);
        stageInfoScoring.text = boldCaps(info.scoring);
        stageInfoBriefing.text = boldCaps(info.briefing);
        Sprite sprite = string.IsNullOrEmpty(info.image) ? null : Resources.Load<Sprite>(info.image);
        stageInfoImage.sprite = sprite;
        stageInfoImage.enabled = sprite != null;
        layoutStageInfo();
    }

    /// <summary>Крестик на панели описания: панель прячется, выбор стейджа и его установка продолжаются.</summary>
    public void hideStageInfo() {
        if (stageInfoPanel != null) stageInfoPanel.SetActive(false);
    }

    /// <summary>
    /// Панель описания подгоняется под содержимое: высота — под тексты (текстовая колонка фиксированной ширины),
    /// ширина левой колонки — под картинку при этой высоте, общая ширина панели = картинка + текст.
    /// </summary>
    private void layoutStageInfo() {
        if (stageInfoCanvas == null) return;
        float procW = Mathf.Round((InfoTextWidth - 12f) * 0.56f);
        float scoreW = InfoTextWidth - 12f - procW;
        // 1. высоты текстов при их ширине (x пока условный, важна только ширина)
        setRect(stageInfoProcedure.rectTransform, 0, 0, procW, 10);
        setRect(stageInfoScoring.rectTransform, 0, 0, scoreW, 10);
        setRect(stageInfoBriefing.rectTransform, 0, 0, InfoTextWidth, 10);
        stageInfoProcedure.ForceMeshUpdate(); stageInfoScoring.ForceMeshUpdate(); stageInfoBriefing.ForceMeshUpdate();
        float rowH = Mathf.Max(stageInfoProcedure.preferredHeight, stageInfoScoring.preferredHeight) + 4f;
        float briefH = stageInfoBriefing.preferredHeight + 4f;
        float rowTop = InfoTop + InfoHeader + 4f;
        float briefTop = rowTop + rowH + InfoGap;
        float height = briefTop + InfoHeader + 4f + briefH + InfoPad;
        // 2. картинка: во всю высоту, ширина по пропорции, не шире предела; без картинки левой колонки нет
        float picH = height - InfoTop - InfoPad;
        float picW = 0f;
        if (stageInfoImage.sprite != null)
            picW = Mathf.Min(Mathf.Round(picH * stageInfoImage.sprite.rect.width / stageInfoImage.sprite.rect.height), InfoPictureMax);
        float cx = InfoPad + (picW > 0 ? picW + 36f : 0f);
        float width = cx + InfoTextWidth + InfoPad;
        // 3. расстановка
        setRect(stageInfoImage.rectTransform, InfoPad, InfoTop, picW, picH);
        setRect(stageInfoProcedureHeader, cx, InfoTop, procW, InfoHeader);
        setRect(stageInfoProcedure.rectTransform, cx, rowTop, procW, rowH);
        setRect(stageInfoScoringHeader, cx + procW + 12f, InfoTop, scoreW, InfoHeader);
        setRect(stageInfoScoring.rectTransform, cx + procW + 12f, rowTop, scoreW, rowH);
        setRect(stageInfoBriefingHeader, cx, briefTop, InfoTextWidth, InfoHeader);
        setRect(stageInfoBriefing.rectTransform, cx, briefTop + InfoHeader + 4f, InfoTextWidth, briefH);
        stageInfoCanvas.sizeDelta = new Vector2(width, height);
        // 4. верх по верху панели Stages; если низ наезжает на главное меню — приподнять ровно на перекрытие
        stageInfoCanvas.localPosition = Vector3.zero;
        if (stageInfoLowerLimit != null) {
            Vector3[] ic = new Vector3[4]; stageInfoCanvas.GetWorldCorners(ic);
            Vector3[] mc = new Vector3[4]; stageInfoLowerLimit.GetWorldCorners(mc);
            float limit = Mathf.Max(mc[1].y, mc[2].y) + 0.01f;
            float bottom = Mathf.Min(ic[0].y, ic[3].y);
            if (bottom < limit) stageInfoCanvas.position += Vector3.up * (limit - bottom);
        }
    }

    /// <summary>Прямоугольник от левого верхнего угла панели: x, y — отступы, w, h — размер (якоря элемента в верхнем левом углу).</summary>
    private static void setRect(RectTransform rt, float x, float y, float w, float h) {
        rt.anchorMin = rt.anchorMax = new Vector2(0, 1);
        rt.pivot = new Vector2(0, 1);
        rt.offsetMin = new Vector2(x, -(y + h));
        rt.offsetMax = new Vector2(x + w, -y);
    }

    /// <summary>Подписи капсом с двоеточием (START POSITION:, SCORING: …) выделяются жирным через rich text TMP.</summary>
    private static string boldCaps(string text) {
        if (string.IsNullOrEmpty(text)) return text;
        return System.Text.RegularExpressions.Regex.Replace(text, @"(?<![A-Za-z])[A-Z][A-Z0-9 \-/&]*[A-Z]:", "<b>$0</b>");
    }

    /// <summary>Пресет по имени — ищется во всех папках-категориях Resources/PresetStages.</summary>
    private TextAsset loadPreset(string fileName) {
        foreach (string category in presetCategories()) {
            TextAsset preset = Resources.Load<TextAsset>("PresetStages/" + category + "/" + fileName);
            if (preset != null) return preset;
        }
        return Resources.Load<TextAsset>("PresetStages/" + fileName);
    }

    private void AddStageButton(string stageName, string category, string subtitle) {
        GameObject btn = Instantiate(loadStageButtonPrefub, readyStagesContainer);
        readyStageCategories[btn] = category;

        var label = btn.GetComponentInChildren<TMP_Text>();
        if (label != null) label.text = stageName;
        var secondary = btn.transform.Find("Content/Background/Elements/Label (1)")?.GetComponent<TMP_Text>();
        if (secondary != null) secondary.text = subtitle;   // код классифаера или категория
        btn.SetActive(isReadyStageVisible(stageName, category));

        var toggle = btn.GetComponentInChildren<UnityEngine.UI.Toggle>();
        if (toggle != null) {
            // группа висит на контейнере в сцене (added component), префаб на неё сослаться не может — связываем здесь
            toggle.group = readyStagesContainer.GetComponent<UnityEngine.UI.ToggleGroup>();
            toggle.onValueChanged.AddListener(isOn => {
                if (isOn) LoadObjects(stageName);
                else cancelStageSelection();
            });
        }

        var deleteBtn = btn.transform.Find("DeleteButton")?.GetComponent<UnityEngine.UI.Button>();
        if (deleteBtn != null) {
            if (category != CategoryCustom) {
                deleteBtn.gameObject.SetActive(false);
            } else {
                deleteBtn.onClick.AddListener(() => RequestDeleteStage(stageName));
            }
        }
    }
    
    /// <summary>Фильтр списка готовых стейджей по подстроке имени (без учёта регистра); пустая строка — показать все.</summary>
    public void filterReadyStages(string query) {
        readyStagesFilter = query.Trim();
        applyReadyStagesFilter();
    }

    /// <summary>Смена категории в дропдауне панели Ready stages (событие WhenSelectionChanged).</summary>
    public void setReadyStagesCategory() {
        UnityEngine.UI.Toggle selected = categoryDropdown.SelectedToggle;
        readyStagesCategory = selected != null ? optionTitle(selected) : CategoryAll;
        applyReadyStagesFilter();
    }

    private void applyReadyStagesFilter() {
        foreach (Transform child in readyStagesContainer) {
            var label = child.GetComponentInChildren<TMP_Text>(true);
            string category;
            readyStageCategories.TryGetValue(child.gameObject, out category);
            child.gameObject.SetActive(label == null || isReadyStageVisible(label.text, category));
        }
    }

    private bool isReadyStageVisible(string stageName, string category) {
        bool categoryOk = readyStagesCategory == CategoryAll || category == readyStagesCategory;
        bool nameOk = readyStagesFilter.Length == 0 ||
                      stageName.IndexOf(readyStagesFilter, System.StringComparison.OrdinalIgnoreCase) >= 0;
        return categoryOk && nameOk;
    }

    public void RequestDeleteStage(string fileName) {
        stageToDelete = fileName;
        deleteConfirmDialog.SetActive(true);
    }
    
    public void ConfirmDeleteStage() {
        if (string.IsNullOrEmpty(stageToDelete)) return;
        string path = Path.Combine(Application.persistentDataPath, stageToDelete + ".json");
        if (File.Exists(path)) File.Delete(path);
        stageToDelete = null;
        deleteConfirmDialog.SetActive(false);
        PopulateReadyStagesMenu();
    }

    public void CancelDeleteStage() {
        stageToDelete = null;
        deleteConfirmDialog.SetActive(false);
    }

    public void LoadObjects(string fileName) {
        RemoveAllObjects();

        string json;
        string path = Path.Combine(Application.persistentDataPath, fileName + ".json");
        if (File.Exists(path)) {
            json = File.ReadAllText(path);
        } else {
            TextAsset preset = loadPreset(fileName);
            if (preset == null) {
                Debug.LogWarning($"Файл '{fileName}' не найден");
                return;
            }
            json = preset.text;
        }

        PlaceStageRootInFrontOfPlayer();

        ObjectDataList wrapper = JsonUtility.FromJson<ObjectDataList>(json);
        if (wrapper.objectDataList != null) objectDataList = wrapper.objectDataList;
        showStageInfo(fileName, wrapper.info);

        foreach (ObjectData data in objectDataList) {
            string baseName = data.prefabName.EndsWith("(Clone)")
                ? data.prefabName[..^7]
                : data.prefabName;
            if (prefabMap.TryGetValue(baseName, out GameObject prefab)) {
                GameObject obj = Instantiate(prefab, stageRoot);
                obj.transform.localPosition = data.position;
                obj.transform.localRotation = data.rotation;
                setUpTargetSounds(obj);
                установленныеМишени.Add(obj);
            } else {
                Debug.LogWarning("Prefab not found in map: " + data.prefabName);
            }
        }

        if (wrapper.shootingZones != null)
            foreach (ShootingZoneData zone in wrapper.shootingZones)
                SpawnShootingZone(zone);

        currentStartMarks = wrapper.startMarks;
        spawnStartMarks(currentStartMarks);

        competitionModeService.stateEnum = StateEnum.MoveStage;
    }

    // ---- стартовые метки: два крестика под ноги, как на схемах USPSA ----
    private void spawnStartMarks(List<Vector3> marks) {
        if (marks == null) return;
        const float half = 0.15f;   // крестик 30 см
        foreach (Vector3 p in marks) {
            for (int i = 0; i < 2; i++) {
                LineRenderer lr = makeLine("StartMark", stageRoot, null, LineWidth * 0.8f);
                lr.positionCount = 2;
                float sx = i == 0 ? 1f : -1f;
                lr.SetPosition(0, new Vector3(p.x - half * sx, p.y + FloorOffset, p.z - half));
                lr.SetPosition(1, new Vector3(p.x + half * sx, p.y + FloorOffset, p.z + half));
                стартовыеМетки.Add(lr.gameObject);
            }
        }
    }

    private void clearStartMarks() {
        foreach (GameObject m in стартовыеМетки) Destroy(m);
        стартовыеМетки.Clear();
        currentStartMarks = null;
    }

    private LineRenderer makeLine(string name, Transform parent, Color? color, float width) {
        var go = new GameObject(name);
        if (parent != null) go.transform.SetParent(parent, false);
        var lr = go.AddComponent<LineRenderer>();
        lr.material = color.HasValue ? new Material(shootingZoneMaterial) { color = color.Value } : shootingZoneMaterial;
        lr.startWidth = width;
        lr.endWidth = width;
        lr.useWorldSpace = false;
        return lr;
    }

    private void placeATarget(GameObject preview, GameObject prefab) {
        triggerPressed = true;
        GameObject obj = Object.Instantiate(prefab, preview.transform.position, preview.transform.rotation, stageRoot);
        setUpTargetSounds(obj);
        установленныеМишени.Add(obj);
    }

    // мишень спавнится из префаба и ссылку на звуки сцены хранить не может — отдаём их ей при установке
    private void setUpTargetSounds(GameObject obj) {
        foreach (TargetScript target in obj.GetComponentsInChildren<TargetScript>()) {
            target.hitSound = metallHitSound;
            target.fallSound = popperFallSound;
        }
    }

    private const float RotateStep = 3f;   // шаг поворота объекта за один шаг стика, градусы

    private void rotateLeft() {
        currentPreview.transform.Rotate(0f, -RotateStep, 0f, Space.Self);
    }

    private void rotateRight() {
        currentPreview.transform.Rotate(0f, RotateStep, 0f, Space.Self);
    }

    // авто-повтор удержания стика, как у клавиатуры: первый шаг сразу, потом пауза и частые повторы
    // работает от любого из двух стиков (Primary* с конкретным контроллером — это его собственный стик)
    private bool ThumbstickStep(OVRInput.Button button) {
        if (!OVRInput.Get(button, OVRInput.Controller.RTouch) && !OVRInput.Get(button, OVRInput.Controller.LTouch)) {
            if (repeatButton == button) repeatButton = OVRInput.Button.None;
            return false;
        }
        if (repeatButton != button) {                 // только начали держать это направление
            repeatButton = button;
            nextRepeatTime = Time.time + RepeatDelay;
            return true;
        }
        if (Time.time >= nextRepeatTime) {
            nextRepeatTime = Time.time + RepeatInterval;
            return true;
        }
        return false;
    }

    private void placeToSurface(GameObject go, RaycastHit hit, float pad = 0.002f) {
        var n = hit.normal.normalized;

        float oldY = go.transform.eulerAngles.y;
        go.transform.rotation = Quaternion.FromToRotation(Vector3.up, n);
        go.transform.rotation = Quaternion.Euler(0f, oldY, 0f);

        Bounds b;
        var cols = go.GetComponentsInChildren<Collider>(true);
        if (cols.Length > 0) {
            Physics.SyncTransforms();
            b = cols[0].bounds; for (int i = 1; i < cols.Length; i++) b.Encapsulate(cols[i].bounds);
        } else {
            var rs = go.GetComponentsInChildren<Renderer>(true);
            if (rs.Length == 0) { go.transform.position = hit.point + n * pad; return; }
            b = rs[0].bounds; for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
        }

        Vector3 ext = b.extents;
        float rN = Vector3.Dot(ext, new Vector3(Mathf.Abs(n.x), Mathf.Abs(n.y), Mathf.Abs(n.z)));
        float pivotToCenterN = Vector3.Dot(b.center - go.transform.position, n);
        go.transform.position = hit.point + n * (rN - pivotToCenterN + pad);
    }

    private void setHighlight(GameObject obj, bool on, Color? color = null) {
        var mpb = new MaterialPropertyBlock();
        if (on) mpb.SetColor("_BaseColor", color ?? new Color(1f, 0.3f, 0.3f, 1f));
        foreach (var r in obj.GetComponentsInChildren<Renderer>())
            r.SetPropertyBlock(mpb);
    }
    
    private void PlaceStageRootInFrontOfPlayer() {
        Transform cam = Camera.main.transform;
        Vector3 forward = new Vector3(cam.forward.x, 0, cam.forward.z).normalized;
        Vector3 xzTarget = cam.position + forward * 2f;

        float floorY = 0f;
        if (Physics.Raycast(new Vector3(xzTarget.x, cam.position.y, xzTarget.z), Vector3.down, out RaycastHit hit, 5f))
            floorY = hit.point.y;

        stageRoot.position = new Vector3(xzTarget.x, floorY, xzTarget.z);
        stageRoot.rotation = Quaternion.LookRotation(-forward);
    }
    
    private void moveStage() {
        if (rayInteractor.State != InteractorState.Normal) return;

        Ray ray = rayInteractor.Ray;
        if (!tryRaycastIgnoringRig(ray, true, out RaycastHit hit)) return;

        // двигаем так, чтобы геометрический центр стейджа оказался в hit.point
        Vector3 center = GetStageCenter();
        Vector3 xzOffset = new Vector3(center.x - stageRoot.position.x, 0f, center.z - stageRoot.position.z);
        stageRoot.position = new Vector3(hit.point.x - xzOffset.x, hit.point.y, hit.point.z - xzOffset.z);

        // вращение вокруг геометрического центра (он теперь в hit.point)
        if (ThumbstickStep(OVRInput.Button.PrimaryThumbstickLeft))
            stageRoot.RotateAround(hit.point, Vector3.up, -5f);
        if (ThumbstickStep(OVRInput.Button.PrimaryThumbstickRight))
            stageRoot.RotateAround(hit.point, Vector3.up, 5f);

        // подтвердить и выйти из режима: курок или grip, как в меню; левый grip приходит из Main
        if (rayTriggerDown || OVRInput.GetDown(OVRInput.Button.PrimaryHandTrigger, OVRInput.Controller.RTouch))
            confirmMoveStage();
    }

    /// <summary>Оставляет стейдж там, где он стоит. Пока луч на меню, не срабатывает.</summary>
    public void confirmMoveStage() {
        if (rayInteractor.State != InteractorState.Normal) return;
        competitionModeService.stateEnum = StateEnum.Idle;
    }

    /// <summary>Ближайшее попадание луча мимо рук и пистолета, а если нужно, и мимо самого стейджа.</summary>
    private bool tryRaycastIgnoringRig(Ray ray, bool ignoreStage, out RaycastHit nearest) {
        nearest = default;
        RaycastHit[] hits = Physics.RaycastAll(ray);
        float bestDist = float.PositiveInfinity;
        bool found = false;
        foreach (var h in hits) {
            if (h.collider.transform.IsChildOf(cameraRig)) continue;
            if (ignoreStage && h.collider.transform.IsChildOf(stageRoot)) continue;
            if (h.distance < bestDist) {
                bestDist = h.distance;
                nearest = h;
                found = true;
            }
        }
        return found;
    }

    private Vector3 GetStageCenter() {
        if (установленныеМишени.Count == 0) return stageRoot.position;

        Vector3 min = Vector3.positiveInfinity;
        Vector3 max = Vector3.negativeInfinity;
        foreach (var obj in установленныеМишени) {
            Vector3 p = obj.transform.position;
            min = Vector3.Min(min, p);
            max = Vector3.Max(max, p);
        }
        return (min + max) / 2f;
    }
    
    public void setMoveStageMode() {
        competitionModeService.stateEnum = StateEnum.MoveStage;
    }

    public void setDrawShootingZoneMode() {
        competitionModeService.stateEnum = StateEnum.DrawShootingZone;
    }

    private void drawShootingZone() {
        if (!inZoneMode) enterZoneMode();
        competitionModeService.hideCommandsText();

        // кнопка B — закончить текущую линию и начать новую; работает независимо от того, куда смотрит луч
        if (OVRInput.GetDown(OVRInput.Button.Two, OVRInput.Controller.RTouch)) {
            finishLine();
            return;
        }

        if (rayInteractor.State != InteractorState.Normal) {
            zonePreviewLine.enabled = false;
            return;
        }

        Ray ray = rayInteractor.Ray;
        if (!tryRaycastFloor(ray, out RaycastHit hit)) {
            zonePreviewLine.enabled = false;
            return;
        }

        Vector3 raw = new Vector3(hit.point.x, hit.point.y + FloorOffset, hit.point.z);
        Vector3 candidate = snapToExisting(raw);   // магнит к ближайшему уже поставленному углу
        bool snapped = candidate != raw;

        if (zonePoints.Count >= 1) {
            zonePreviewLine.enabled = true;
            zonePreviewLine.positionCount = 2;
            zonePreviewLine.SetPosition(0, zonePoints[zonePoints.Count - 1]);
            zonePreviewLine.SetPosition(1, candidate);
        } else {
            zonePreviewLine.enabled = false;
        }

        if (OVRInput.Get(OVRInput.Axis1D.PrimaryIndexTrigger, rayController) == 0) zoneTriggerPressed = false;

        if (!zoneTriggerPressed &&
            (Keyboard.current.spaceKey.wasPressedThisFrame || rayTriggerDown)) {
            zoneTriggerPressed = true;
            addZonePoint(candidate);

            // клик по примагниченной точке → контур замкнут: фиксируем и выходим в Idle
            if (snapped && zonePoints.Count >= 3) {
                finalizeCurrentZone();
                competitionModeService.stateEnum = StateEnum.Idle;
            }
        }
    }

    // ближайшее пересечение луча именно с полом: невидимые коллайдеры (бокс меню, рука) не мешают
    private bool tryRaycastFloor(Ray ray, out RaycastHit floorHit) {
        floorHit = default;
        float bestDist = float.PositiveInfinity;
        bool found = false;
        foreach (var h in Physics.RaycastAll(ray)) {
            if (!h.collider.gameObject.name.Equals("MegaFloor")) continue;
            if (h.distance < bestDist) {
                bestDist = h.distance;
                floorHit = h;
                found = true;
            }
        }
        return found;
    }

    private void addZonePoint(Vector3 candidate) {
        zonePoints.Add(candidate);
        zoneLine.positionCount = zonePoints.Count;
        zoneLine.SetPosition(zonePoints.Count - 1, candidate);

        if (zonePoints.Count == 1) showZoneHint();   // появился незакреплённый хвост
    }

    // если курсор рядом с уже поставленной точкой — возвращаем её координаты (магнит)
    private Vector3 snapToExisting(Vector3 candidate) {
        foreach (Vector3 p in zonePoints)
            if (Vector3.Distance(p, candidate) <= SnapRadius) return p;
        return candidate;
    }

    private void enterZoneMode() {
        inZoneMode = true;
        zoneTriggerPressed = false;
        zonePoints.Clear();

        currentZone = new GameObject("ShootingZone");
        currentZone.transform.SetParent(stageRoot, false);
        currentZone.AddComponent<ShootingZoneMarker>();

        zoneLine = currentZone.AddComponent<LineRenderer>();
        configureZoneLine(zoneLine);
        zoneLine.useWorldSpace = true;   // world пока рисуем, в локальные конвертируем при замыкании
        zoneLine.loop = false;
        zoneLine.positionCount = 0;

        GameObject preview = new GameObject("ShootingZonePreview");
        preview.transform.SetParent(currentZone.transform, false);
        zonePreviewLine = preview.AddComponent<LineRenderer>();
        configureZoneLine(zonePreviewLine);
        zonePreviewLine.useWorldSpace = true;
        zonePreviewLine.positionCount = 0;
        zonePreviewLine.enabled = false;

        hideZoneHint();   // подсказка появится, когда повиснет хвост первой точки
    }

    private void showZoneHint() {
        if (zoneHintMessage == null) return;
        var label = zoneHintMessage.GetComponentInChildren<TMP_Text>(true);
        if (label != null) label.text = "Click \"B\" to cancel";
        zoneHintMessage.SetActive(true);
    }

    private void hideZoneHint() {
        if (zoneHintMessage != null) zoneHintMessage.SetActive(false);
    }

    // закончить текущую линию (B) и сразу начать новую — остаёмся в режиме рисования
    private void finishLine() {
        if (zonePoints.Count >= 2) finalizeCurrentZone();
        else discardCurrentZone();
        enterZoneMode();
    }

    private void finalizeCurrentZone() {
        // переводим world-точки в локальные относительно stageRoot, чтобы линия ехала со стейджем
        zoneLine.useWorldSpace = false;
        zoneLine.positionCount = zonePoints.Count;
        for (int i = 0; i < zonePoints.Count; i++)
            zoneLine.SetPosition(i, stageRoot.InverseTransformPoint(zonePoints[i]));
        zoneLine.loop = false;

        if (zonePreviewLine != null) Destroy(zonePreviewLine.gameObject);
        зоныСтрельбы.Add(currentZone);
        clearCurrentZoneRefs();
    }

    private void discardCurrentZone() {
        if (currentZone != null) Destroy(currentZone);
        clearCurrentZoneRefs();
    }

    private void clearCurrentZoneRefs() {
        currentZone = null;
        zoneLine = null;
        zonePreviewLine = null;
        zonePoints.Clear();
        hideZoneHint();   // хвоста больше нет — подсказка не нужна
    }

    private void exitZoneMode() {
        inZoneMode = false;
        hideZoneHint();
        if (currentZone == null) return;
        if (zonePoints.Count >= 2) finalizeCurrentZone();  // сохраняем незамкнутую линию
        else discardCurrentZone();                          // одиночная точка — выбрасываем
    }

    private void configureZoneLine(LineRenderer lr) {
        lr.material = shootingZoneMaterial;
        lr.startWidth = LineWidth;
        lr.endWidth = LineWidth;
    }

    private List<ShootingZoneData> CollectShootingZones() {
        var result = new List<ShootingZoneData>();
        foreach (GameObject zone in зоныСтрельбы) {
            var lr = zone.GetComponent<LineRenderer>();
            var pts = new List<Vector3>(lr.positionCount);
            for (int i = 0; i < lr.positionCount; i++) {
                // точки линии локальны относительно зоны; переводим в локальные относительно stageRoot
                Vector3 world = zone.transform.TransformPoint(lr.GetPosition(i));
                pts.Add(stageRoot.InverseTransformPoint(world));
            }
            result.Add(new ShootingZoneData { points = pts, closed = lr.loop });
        }
        return result;
    }

    private void SpawnShootingZone(ShootingZoneData data) {
        spawnZoneFromLocalPoints(data.points);
    }
}