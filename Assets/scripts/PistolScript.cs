using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

public class PistolScript : MonoBehaviour {
    public ParticleSystem muzzleFlash; 
    public ParticleSystem splash; 
    
    [SerializeField] private int maxMagHistory = 2;
    private readonly Queue<GameObject> magQueue = new();
    private readonly HashSet<GameObject> magSet = new();
    
    [SerializeField] 
    private float bulletSpeed;
    public  float roundThrowSpeed;
    public Boolean triggerPressed = false;
    public GameObject bulletPrefub;
    public GameObject roundPrefub;
    public GameObject casePrefub;
    private GameObject magazine;
    private GameObject roundInChamber = null;
    
    public AudioSource shotSound;
    public AudioSource emptyShotSound;
    public AudioSource magazineOutSound;
    public AudioSource magazineInSound;
    
    private SlideScript slideScript;

    [SerializeField] public Transform bulletPoint;
    private Transform throwRoundPoint;
    public GameObject codeObject;
    private Main mainScript;
    private MagazineScript magazineScript;
    
    private Boolean roundInChamberFlag = false;
    private Boolean firedRound = false;
    private Boolean magazineLockedInPistol = true;
    private Boolean inShooting = false;

    private Quaternion originalRotation;
    private Transform magazineRootTransform;

    [SerializeField, Range(0f, 1f)] private float triggerBreakPoint = 0.84f;  // срыв, доля сырого хода курка
    [SerializeField, Range(0f, 1f)] private float triggerResetPoint = 0.15f;  // сброс; рабочее значение — в инспекторе Glock17. Датчик отпущенного курка не всегда доходит до 0
    private const float partialReleaseTravel = 0.5f;                          // отпущен ниже этого, но не до сброса — неполный сброс
    private const float touchedTriggerTravel = 0.05f;                         // ход, с которого курок считается тронутым
    private float triggerPeak;                                                // максимум хода за нажатие, для подбора порогов по логам
    private float triggerMinWhilePressed = 1f;                                // минимум хода после срыва: видно, доходит ли курок макета до 0
    private float triggerBreakTime;                                           // когда были срыв и сброс: по логам видно ложный сброс при удержанном курке
    private float triggerResetTime;
    private bool strikerDead = false;                                         // ударник спущен вхолостую, нужен отвод затвора

    public bool hammerDown = false;
    const float tolDeg = 25f;
    
    private OVRInput.HapticsAmplitudeEnvelopeVibration _vibration = new OVRInput.HapticsAmplitudeEnvelopeVibration();
    
    void Start() {
        originalRotation = transform.localRotation;
        magazineScript = magazine.GetComponent<MagazineScript>();
        _vibration.Duration = 0.15f;
        _vibration.Samples = new[] { 1f };
        _vibration.SamplesCount = 1;
        shotSound.volume = 1.0f;

        mainScript = codeObject.GetComponent<Main>();
    }
    
    void Update() {
        if (!mainScript.menuController.menu.gameObject.activeSelf) {
            shootActionIfNeeded();

            if (OVRInput.GetDown(OVRInput.Button.Two, OVRInput.Controller.LTouch)) mainScript.builderService.clearHoles();
            if (Keyboard.current.uKey.wasPressedThisFrame || OVRInput.GetDown(OVRInput.Button.Two, OVRInput.Controller.RTouch)) releaseMagazine();
        }
    }

    private void Awake() {
        magazineRootTransform = transform.Find("MagazineRoot");
        
        magazine = findMagazine().gameObject;
        rememberMagazine(magazine);
        slideScript = transform.Find("Slide").GetComponent<SlideScript>();
        throwRoundPoint = transform.Find("throwRoundPoint").transform;
        
#if UNITY_EDITOR
        roundInChamberFlag = true;
#endif
    }
    
    public bool isMagazineLockedInPistol() {
        return magazineLockedInPistol;
    }

    public MagazineScript getMagazineScript() {
        return magazineScript;
    }
    
    public void removeMagazineLink() {
        magazine = null;
    }
    
    public bool hasMagazineChild() {
        return magazine != null;
    }

    public void setMagazineToPistolHierarchy(GameObject magazine) {
        magazineScript = magazine.GetComponent<MagazineScript>();
        this.magazine = magazine;
        
        rememberMagazine(magazine);
    }

    public void setMagRoundCount(int roundCount) {
        magazineScript.setRoundCount(roundCount);
    }

    private void rememberMagazine(GameObject magazine) {
        if (!magazine) return;
        purgeNulls();                         // чистим мёртвые ссылки
        if (!magSet.Add(magazine)) return;       // уже есть — не добавляем
        magQueue.Enqueue(magazine);
        if (magQueue.Count > maxMagHistory) evictOldest();
    }
    
    private void evictOldest() {
        while (magQueue.Count > 0) {
            var oldest = magQueue.Dequeue();
            if (!oldest) continue;            // пропускаем уничтоженные
            magSet.Remove(oldest);
            if (oldest == magazine) break;    // текущий вставленный не трогаем
            Destroy(oldest);                  // удаляем из сцены
            break;
        }
    }
    
    // удаляем null из очереди и пересобираем set
    private void purgeNulls() {
        if (magQueue.Count == 0) return;
        int n = magQueue.Count;
        bool needRebuild = false;
        for (int i = 0; i < n; i++) {
            var go = magQueue.Dequeue();
            if (go) magQueue.Enqueue(go); else needRebuild = true;
        }
        if (needRebuild) {
            magSet.Clear();
            foreach (var go in magQueue) magSet.Add(go);
        }
    }

    /*
     * проверяю позицию, если пистолет накланен вниз. типа в кобуре
     */
    private void checkIfPistolInHolster() {
        if (mainScript.competitionModeService.hummerDownCommandGiven) {
            Vector3 barrelDir = -transform.forward;
            if (Vector3.Angle(barrelDir, Vector3.down) <= tolDeg) {
                mainScript.competitionModeService.clearHintShotTime();
            }
        }
    }

    /**
     * задаёт позу покоя пистолета относительно контроллера: к ней пистолет возвращается после отдачи
     */
    public void setRestPose(Vector3 localPosition, Quaternion localRotation) {
        resetRecoil();
        originalRotation = localRotation;
        transform.localPosition = localPosition;
        transform.localRotation = localRotation;
    }

    /**
     * гасит накопленный подброс отдачи
     */
    private void resetRecoil() {
        recoilPitch = recoilYaw = 0f;
        recoilPitchVel = recoilYawVel = 0f;
    }

    private void LateUpdate() {
        checkIfPistolInHolster();
        applyRecoil();
        hideWhileUntracked();
    }

    // в кобуре контроллер теряет трекинг и пистолет «прыгает» по воздуху — пока трекинга нет, просто не рисуем его
    private readonly List<Renderer> hiddenRenderers = new();
    private HandednessService handedness;
    private bool handednessSearched;

    private void hideWhileUntracked() {
        if (!handednessSearched) { handedness = FindAnyObjectByType<HandednessService>(); handednessSearched = true; }
        OVRInput.Controller controller = handedness != null && handedness.IsLeftHanded ? OVRInput.Controller.LTouch : OVRInput.Controller.RTouch;
        bool tracked = OVRInput.GetControllerPositionTracked(controller);
        if (!tracked && hiddenRenderers.Count == 0) {
            foreach (var r in GetComponentsInChildren<Renderer>()) {
                if (!r.enabled) continue;
                r.enabled = false;
                hiddenRenderers.Add(r);
            }
        } else if (tracked && hiddenRenderers.Count > 0) {
            foreach (var r in hiddenRenderers) if (r != null) r.enabled = true;
            hiddenRenderers.Clear();
        }
    }

    public Transform findMagazine() {
        foreach (Transform child in magazineRootTransform.GetComponentsInChildren<Transform>(false)) {
            if (child == magazineRootTransform) continue; 
            if (child.name.Contains("Magazine")) {
                return child;
            }
        }
        return null;
    }

    private void releaseMagazine() {
        if (magazineLockedInPistol) {
            //todo сделать чтобы эти вещи сетались когда магазин установлен.
            magazine = findMagazine()?.gameObject;
            magazineScript = magazine.GetComponent<MagazineScript>();
            
            magazineOutSound.PlayOneShot(magazineOutSound.clip);
            
            magazineLockedInPistol = false;
            var magazineRigidbody = magazine.GetComponent<Rigidbody>();
            magazineRigidbody.isKinematic = false;
            magazineRigidbody.useGravity = true;
            
            //magazine.transform.SetParent(null);
            //magazineScript.handGrabInteraction.SetActive(true);//todo temp
            
            magazineScript.setIsMagazineMovingInGunTrue();
        } else {
            //todo yp сделать другой звук
        }
    }

    /**
     * курок с гистерезисом: выстрел в момент срыва (ход >= triggerBreakPoint),
     * следующий — только после отпуска до точки сброса (ход <= triggerResetPoint) и нового полного нажатия
     */
    void shootActionIfNeeded() {
        float trigger = readTriggerTravel();

        if (triggerPressed) {
            releaseTriggerIfReset(trigger);
            return;
        }

        logIncompletePull(trigger);

        if (trigger >= triggerBreakPoint || Keyboard.current.spaceKey.wasPressedThisFrame) {
            triggerBreakTime = Time.time;
            Debug.Log($"[Trigger] срыв на {trigger:F2}, после сброса {Time.time - triggerResetTime:F3} с, {slideScript.describePosition()}");
            pullTrigger();
        }
    }

    /**
     * сырой ход курка без мёртвой зоны: OVRInput на Quest обнуляет первые 20% хода (AXIS_DEADZONE_THRESHOLD),
     * из-за этого курок считался отпущенным, хотя физически был ещё чуть нажат
     */
    private float readTriggerTravel() {
        return OVRPlugin.GetControllerState6((uint)OVRPlugin.Controller.RTouch).RIndexTrigger;
    }

    /**
     * курок нажат: ждёт точку сброса; если его отпустили не до конца и снова дожали, пишет об этом в лог
     */
    private void releaseTriggerIfReset(float trigger) {
        if (trigger <= triggerResetPoint && !Keyboard.current.spaceKey.isPressed) {
            triggerPressed = false;
            triggerMinWhilePressed = 1f;
            triggerResetTime = Time.time;
            Debug.Log($"[Trigger] сброс на {trigger:F2}, после срыва {Time.time - triggerBreakTime:F3} с, контроллер подключён={OVRInput.IsControllerConnected(OVRInput.Controller.RTouch)}");
            return;
        }

        triggerMinWhilePressed = Mathf.Min(triggerMinWhilePressed, trigger);
        if (trigger >= triggerBreakPoint && triggerMinWhilePressed < partialReleaseTravel) {
            Debug.Log($"[Trigger] нет сброса: курок отпущен только до {triggerMinWhilePressed:F3}, сброс на {triggerResetPoint:F3}");
            triggerMinWhilePressed = 1f;
        }
    }

    /**
     * пишет в лог, если курок тронули и отпустили, не дожав до срыва
     */
    private void logIncompletePull(float trigger) {
        triggerPeak = Mathf.Max(triggerPeak, trigger);
        if (trigger <= triggerResetPoint && triggerPeak > touchedTriggerTravel) {
            Debug.Log($"[Trigger] недожат: максимум хода {triggerPeak:F2}, срыв на {triggerBreakPoint:F2}");
            triggerPeak = 0f;
        }
    }

    /**
     * срыв курка: выстрел, холостой щелчок или ничего, если затвор не закрыт либо ударник уже спущен
     */
    private void pullTrigger() {
        triggerPressed = true;
        triggerPeak = 0f;
        logTriggerBlockIfNeeded();

        if (!slideScript.isInBattery()) return;   // затвор ходит или не дослал патрон — курок не срабатывает, без звука
        if (strikerDead) return;                  // после пустого щелчка курок мёртвый до передёргивания

        if (roundInChamberFlag && !inShooting) {
            inShooting = true;
            shoot();
        } else {
            emptyShoot();
        }
    }

    /**
     * пишет в лог, почему нажатие курка не даст выстрела
     */
    private void logTriggerBlockIfNeeded() {
        bool inBattery = slideScript.isInBattery();
        if (inBattery && !strikerDead && roundInChamberFlag && !inShooting) return;
        Debug.Log($"[Trigger] выстрела нет: затвор закрыт={inBattery}, ударник спущен={strikerDead}, патрон в патроннике={roundInChamberFlag}, цикл выстрела не завершён={inShooting}");
    }

    /**
     * затвор отведён — ударник снова взведён
     */
    public void cockStriker() {
        strikerDead = false;
    }

    private void emptyShoot() {
        strikerDead = true;
        emptyShotSound.PlayOneShot(emptyShotSound.clip);
        if (mainScript.competitionModeService.hummerDownCommandGiven) {
            hammerDown = true;
        }
    }

    private void shoot() {
        OVRInput.SetControllerHapticsAmplitudeEnvelope(_vibration, OVRInput.Controller.RTouch);
        var bullet = Instantiate(bulletPrefub);
        var bulletRigidbody = bullet.GetComponent<Rigidbody>();
        bullet.transform.position = bulletPoint.position;
        bullet.transform.rotation = bulletPoint.rotation;
        bulletRigidbody.linearVelocity = bulletPoint.forward * bulletSpeed;
        
        shotSound.PlayOneShot(shotSound.clip);
        mainScript.competitionModeService.registerShotTime();

        firedRound = true;
        Destroy(bullet, 1);
        visualEffect();
    }

    private void visualEffect() {
        muzzleFlash.Play();
        splash.Play();
        
        recoil();
        slideScript.runSliderAnimation();
    }

    public void moveRoundFromMagazineToChamber() {
        if (magazineLockedInPistol && magazineScript.getRoundCount() > 0) {
            setRoundToChamber();
            cockStriker();   // досланный патрон всегда готов к выстрелу
            firedRound = false;
            if (mainScript.competitionModeService.roundsCount == RoundsCount.Normal) { // декременчу патроны, если режим normal
                magazineScript.decrementRoundCount();
            }
            inShooting = false;
        }
    }

    public bool shouldSliderLock() {
        return magazineLockedInPistol && magazineScript.getRoundCount() == 0;
    }
    
    private void setRoundToChamber() {
        Vector3 localPos = new Vector3(0.000609999988f, 0.0178599991f, -0.0188299995f);
        Quaternion localRot = Quaternion.Euler(new Vector3(-1535.621f, 2.356003f, -0.4459839f));
        Vector3 localScale = new Vector3(1f, 1f, 1f);

        roundInChamber = Instantiate(roundPrefub, transform, false); // false = не в мировых, сразу в локальных
        roundInChamber.transform.localPosition = localPos;
        roundInChamber.transform.localRotation = localRot;
        roundInChamber.transform.localScale   = localScale;
        roundInChamber.GetComponent<CapsuleCollider>().enabled = false;

        var roundInChamberRigidbody = roundInChamber.GetComponent<Rigidbody>();
        roundInChamberRigidbody.isKinematic = true;
        roundInChamberRigidbody.useGravity = false;
        
        roundInChamberFlag = true;
    }
    
    public Boolean isRoundInChamber() {
        return roundInChamberFlag;
    }
    
    [SerializeField] private float returnDuration = 0.15f;   // время пружинного возврата, 0.12–0.18 c
    [SerializeField] private float recoilUp = 10f;           // подброс вверх за выстрел, градусы
    [SerializeField] private float recoilSide = 3f;          // разброс вбок за выстрел, градусы
    [SerializeField] private float maxPitch = 25f;           // потолок накопленного подброса вверх
    [SerializeField] private float maxYaw = 8f;              // потолок бокового ухода

    private float recoilPitch, recoilYaw;        // накопленный подброс: копится поверх — второй выстрел выше
    private float recoilPitchVel, recoilYawVel;

    // мгновенный импульс отдачи; добавляется к текущему подбросу, а не к изначальному положению
    private void recoil() {
        recoilPitch = Mathf.Clamp(recoilPitch + recoilUp + UnityEngine.Random.Range(-1f, 1f), 0f, maxPitch);
        recoilYaw   = Mathf.Clamp(recoilYaw + UnityEngine.Random.Range(-recoilSide, recoilSide), -maxYaw, maxYaw);
    }

    // пружинный возврат к нулю с критическим демпфированием; вызывается из LateUpdate
    private void applyRecoil() {
        bool settled = Mathf.Abs(recoilPitch) < 0.01f && Mathf.Abs(recoilYaw) < 0.01f
                       && Mathf.Abs(recoilPitchVel) < 0.01f && Mathf.Abs(recoilYawVel) < 0.01f;
        if (settled) {
            if (recoilPitch != 0f || recoilYaw != 0f) {   // один раз довернуть ровно в ноль и перестать трогать
                recoilPitch = recoilYaw = 0f;
                transform.localRotation = originalRotation;
            }
            return;
        }
        recoilPitch = Mathf.SmoothDampAngle(recoilPitch, 0f, ref recoilPitchVel, returnDuration);
        recoilYaw   = Mathf.SmoothDampAngle(recoilYaw,   0f, ref recoilYawVel,   returnDuration);
        transform.localRotation = originalRotation * Quaternion.Euler(recoilPitch, recoilYaw, 0f);
    }
    
    public void removeRoundFromChamber(bool manual) {
        roundInChamberFlag = false;
        Destroy(roundInChamber);
        roundInChamber = null;

        GameObject caseOrRound = null;
        
        if (firedRound) {
            caseOrRound = Instantiate(casePrefub);
        } else {
            caseOrRound = Instantiate(roundPrefub);
        }
        
        var roundRigidbody = caseOrRound.GetComponent<Rigidbody>();
        roundRigidbody.isKinematic = false;
        caseOrRound.transform.position = throwRoundPoint.position;
        caseOrRound.transform.rotation = transform.rotation;
        
        caseOrRound.transform.localScale = Vector3.one * 3f;
        
        roundRigidbody.ResetCenterOfMass();
        roundRigidbody.centerOfMass = Vector3.zero;
        
        roundRigidbody.angularVelocity = UnityEngine.Random.insideUnitSphere * 7f;

        // Генерация направления с отклонением до 40°
        Vector3 direction = throwRoundPoint.forward;
        Quaternion tiltX = Quaternion.AngleAxis(UnityEngine.Random.Range(-20f, 20f), throwRoundPoint.right);
        Quaternion tiltY = Quaternion.AngleAxis(UnityEngine.Random.Range(-20f, 20f), throwRoundPoint.up);
        direction = tiltY * tiltX * direction;
        
        // Случайный множитель силы: 70%–130%
        var forceMultiplier = 0f;
        
        if (manual) {
            forceMultiplier = UnityEngine.Random.Range(0.2f, 0.5f);
        } else {
            forceMultiplier = UnityEngine.Random.Range(0.7f, 1.3f);
        }
        
        roundRigidbody.linearVelocity = direction.normalized * (roundThrowSpeed * forceMultiplier);
        
        Destroy(caseOrRound, 15);
    }

    public void setMagazineLocked(Boolean magazineLocked) {
        if (magazineLocked) {
            magazine = findMagazine()?.gameObject;
            magazineScript = magazine.GetComponent<MagazineScript>();
            magazineInSound.PlayOneShot(magazineInSound.clip);
        } 
        magazineLockedInPistol = magazineLocked;
    }

    /**
     * moving or locked
     */
    public bool isMagazineInPistol() {
        if (magazine is null) {
            return false;
        } else {
            return true;
        }
    }

    void Template() {
        if (OVRInput.Get(OVRInput.Button.SecondaryShoulder)) {
            //int a = 2;
            Debug.Log("A button pressed");
        }
        
        if (OVRInput.Get(OVRInput.Button.SecondaryThumbstick)) { //��������� ����������, ������ �����
            //int a = 2;
            Debug.Log("A button pressed");
        }
        
        if (OVRInput.Get(OVRInput.Button.SecondaryTouchpad)) {
            //int a = 2;
            Debug.Log("A button pressed");
        }
        
        if (OVRInput.Get(OVRInput.Button.SecondaryHandTrigger)) { //��������� ����������, ������� �����
            //int a = 2;
            Debug.Log("A button pressed");
        }
        
        if (OVRInput.Get(OVRInput.Button.SecondaryIndexTrigger)) { //��������� ����������, �����
            //int a = 2;
            Debug.Log("A button pressed");
        }
        
        if (OVRInput.Get(OVRInput.Button.SecondaryThumbstickDown)) { //��������� ����������, ���� ����
            //int a = 2;
            Debug.Log("A button pressed");
        }
        
        if (OVRInput.Get(OVRInput.Button.SecondaryThumbstickRight)) { //��������� ����������, ���� ������
            //int a = 2;
            Debug.Log("A button pressed");
        }

        if (OVRInput.Controller.RTouch.Equals(true)) {
            //int i = 3;
            Debug.Log("A button pressed");
        }
        
        if (OVRInput.Get(OVRInput.Button.Any)) {
            //int a = 2;
            Debug.Log("A button pressed");
        }

        if (OVRInput.Get(OVRInput.Button.One)) {  //������ � �����, ������� ��� �������
            //int a = 2;
            Debug.Log("A button pressed");
        }

        if (OVRInput.Get(OVRInput.Button.Two)) {  //������ B
            //int a = 2;
            Debug.Log("A button pressed");
        }

        if (OVRInput.Get(OVRInput.Button.Three)) {  //������ X
            //int a = 2;
            Debug.Log("A button pressed");
        }

        if (OVRInput.Get(OVRInput.Button.Four)) {  //������ Y
            //int a = 2;
            Debug.Log("A button pressed");
        }
         
        if (OVRInput.Get(OVRInput.Button.Start)) {  //������ left menu
            //int a = 2;
            Debug.Log("A button pressed");
        }

        if (OVRInput.Get(OVRInput.Button.Back)) {  // 
            //int a = 2;
            Debug.Log("A button pressed");
        }

        if (OVRInput.Get(OVRInput.Button.Down)) {  //��������� ����������, ���� ����
            //int a = 2;
            Debug.Log("A button pressed");
        }

        if (OVRInput.Get(OVRInput.Button.Left)) {  //��������� ����������, ���� ����� 
            //int a = 2;
            Debug.Log("A button pressed");
        }

        if (OVRInput.Get(OVRInput.Button.Up)) {  //��������� ����������, ���� �����
            //int a = 2;
            Debug.Log("A button pressed");
        }

        if (OVRInput.Get(OVRInput.Button.DpadDown)) {  // 
            //int a = 2;
            Debug.Log("A button pressed");
        }

        if (OVRInput.Get(OVRInput.Button.PrimaryThumbstick)) {  //��������� ����������, ������ ����� 
            //int a = 2;
            Debug.Log("A button pressed");
        }

        /*        if (OVRInput.Get(OVRInput.Controller.RHand)) {  //������ 
                    //int a = 2;
                    Debug.Log("A button pressed");
                }*/

        //float IndexTrigger_Value = OVRInput.Get(OVRInput.Axis1D.PrimaryIndexTrigger, controller);

        if (OVRInput.Get(OVRInput.Axis1D.PrimaryIndexTrigger) > 0) {  //��������� ����������, �����. ������� �������
            Debug.Log("A button pressed");
        }

        if (OVRInput.Get(OVRInput.Axis1D.PrimaryIndexTrigger) > 0) {  // 
            Debug.Log("A button pressed");
        }

        if (OVRInput.GetDown(OVRInput.Button.One)) {  //������ � �������
            Debug.Log("A button pressed");
        }
        
        //RawButton - конкретная кнопка конкретного контроллера. без праймари-секондари
        
        if (OVRInput.Get(OVRInput.RawAxis1D.RIndexTrigger) > 0) {  //������ � ������� //TODO ПРОТЕСТИТЬ. ДОЛЖЕН БЫТЬ ПРАВЫЙ КУРОК!!!
            Debug.Log("A button pressed");
        }
        
        // if (OVRInput.Get(OVRInput.Axis1D.SecondaryHandTrigger, OVRInput.Controller.Touch)) {
        //     
        // }
    }
}
