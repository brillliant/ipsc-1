using System;
using Meta.XR.MRUtilityKit;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Serialization;
using UnityEngine.UI;

public class Main : MonoBehaviour {
    [HideInInspector] public Boolean isHandKeepingMagazine;
    public GameObject effectMeshObject;
    private string targetLayer = "Character";

    private GameObject pistol;
    
    private PistolScript pistolScript;
    private FloorScript floorScript;

    private MeshRenderer pushHandPointOnPistolMesh;
    private GameObject leftHand;
    private MeshRenderer pushMagazinePointOnHandMesh;

    private EffectMesh effectMeshScript;//todo added for demo
    private bool debugOn;

    [HideInInspector] public MenuController menuController;
    [HideInInspector] public CompetitionModeService competitionModeService;
    [HideInInspector] public BuilderService builderService;
    
    void Start() {
        InvokeRepeating(nameof(setHandColliderLayer), 1f, 1f);
        pistol = GameObject.Find("Glock17");
        pistolScript = pistol.GetComponent<PistolScript>();
        floorScript = GetComponent<FloorScript>();

        effectMeshScript = effectMeshObject.GetComponent<EffectMesh>();//todo added for demo

        pushHandPointOnPistolMesh = pistol.transform.Find("pushHandPoint/Sphere").gameObject.GetComponent<MeshRenderer>();
        pushMagazinePointOnHandMesh = GameObject.Find("pushMagazinePointOnHand").gameObject.GetComponent<MeshRenderer>();
        leftHand = GameObject.Find("OpenXRLeftHand").transform.Find("LeftHand").gameObject;

        menuController = GetComponent<MenuController>();
        menuController.init(() => builderService.clearPreview());

        competitionModeService = GetComponent<CompetitionModeService>();
        competitionModeService.init(pistolScript);

        builderService = GetComponent<BuilderService>();
        
        if (OVRManager.display != null && OVRManager.display.displayFrequenciesAvailable != null) {
            OVRManager.display.displayFrequency = 90.0f;
        }
    }

    void Update() {
        if (Keyboard.current.pKey.wasPressedThisFrame || OVRInput.GetDown(OVRInput.Button.PrimaryThumbstick, OVRInput.Controller.LTouch))
            menuController.showHideMenu(pistol.activeSelf);

        if (OVRInput.GetDown(OVRInput.Button.PrimaryThumbstickDown, OVRInput.Controller.LTouch) ||
            Keyboard.current.mKey.wasPressedThisFrame) showHideDebugMesh();

        if (Keyboard.current.oKey.wasPressedThisFrame) competitionModeService.startStopRange();
        // левый grip — старт/стоп прогона, а пока стейдж на луче — подтверждение его места
        if (OVRInput.GetDown(OVRInput.Button.PrimaryHandTrigger, OVRInput.Controller.LTouch)) {
            if (competitionModeService.stateEnum == StateEnum.MoveStage) builderService.confirmMoveStage();
            else competitionModeService.startStopRange();
        }
        // стик вверх — сброс прогона; работает и после финиша, пока на экране висит «Your time»
        if (OVRInput.GetDown(OVRInput.Button.PrimaryThumbstickUp, OVRInput.Controller.LTouch)
            && (competitionModeService.isShootMode() || competitionModeService.readyText.gameObject.activeSelf))
            competitionModeService.interruptAttempt();

        if (floorScript.IsCalibrating && OVRInput.GetDown(OVRInput.Button.PrimaryIndexTrigger, OVRInput.Controller.RTouch))
            floorScript.ConfirmCalibration();

        // синие дебаг-точки видны только когда включён дебаг И подсвечен пол — иначе рассинхрон
        bool pointsVisible = debugOn && floorScript.highlight;
        pushHandPointOnPistolMesh.enabled = pointsVisible;
        pushMagazinePointOnHandMesh.enabled = pointsVisible;
    }

    void setHandColliderLayer() {
        GameObject capsules = GameObject.Find("Capsules");
        if (capsules == null) return;

        int layer = LayerMask.NameToLayer(targetLayer);
        SetLayerRecursive(capsules, layer);
        CancelInvoke(nameof(setHandColliderLayer));
    }

    void SetLayerRecursive(GameObject obj, int layer) {
        obj.layer = layer;
        foreach (Transform child in obj.transform)
            SetLayerRecursive(child.gameObject, layer);
    }

    private void showHideDebugMesh() {
        debugOn = !debugOn;
        leftHand.SetActive(debugOn);
        floorScript.highlight = debugOn;
        effectMeshScript.HideMesh = !debugOn;
        // сами синие точки включаются в Update и гаснут вместе с полом
    }
}