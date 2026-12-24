using System;
using Oculus.Interaction;
using UnityEngine;

public class SlideScript : MonoBehaviour {
    [SerializeField] private OneGrabTranslateTransformer oneGrabTranslateTransformer;
    
    private Vector3 localPosition0;
    private Vector3 localRotation0;
    private PistolScript pistolScript;
    
    public AudioSource sliderBackSound;
    public AudioSource sliderReleaseSound;
    float maxOffset = 0.009f;
    
    private Animator sliderAnimator;
    private Boolean sliderAnimationRunning;
    private bool slideLockedFlag = false;
    private bool pendingLock;
    
    private ConfigurableJoint configurableJoint;
    private Vector3 connectedAnchor;
    private const float погрешностьМеханизма = 0.001f;
    private Main mainScript;
    private BoxCollider boxCollider;
    
    private float holdSlideTimer = 0f;
    private const float delayToShowEmptyChamber = 2f;

    // стик макета может не доходить до -1: затвор встаёт в крайнее заднее уже при таком отклонении стика вниз
    [SerializeField, Range(0.3f, 1f)] private float stickFullTravel = 0.6f;
    // после возврата затвора вперёд новое передёргивание не засчитывается это время — гасим дребезг стика в конце хода
    [SerializeField] private float rackCooldown = 0.25f;
    private float lastReturnTime = -10f;
    private const float returnedThreshold = 0.002f;   // ближе этого к переднему положению затвор считается вернувшимся
    private float stickPeak;   // максимум стика за одно передёргивание, для подбора stickFullTravel по логам

    private void Awake() {
        sliderAnimator = GetComponent<Animator>();
        sliderAnimator.enabled = false;
        localPosition0 = transform.localPosition;
        localRotation0 = transform.localEulerAngles;
        
        startZ = localPosition0.z;
        backZ = startZ + maxOffset + погрешностьМеханизма;
        
        pistolScript = GetComponentInParent<PistolScript>();
        
        configurableJoint = GetComponent<ConfigurableJoint>();
        
        configurableJoint.autoConfigureConnectedAnchor = false;
        connectedAnchor = configurableJoint.connectedAnchor;
        
        mainScript = GameObject.Find("codeObject").GetComponent<Main>();;
        boxCollider = GetComponent<BoxCollider>();
    }

    /**
     * пистолет спрятали (меню) посреди анимации выстрела: её ивенты уже не придут, завершаем цикл сами
     */
    private void OnEnable() {
        if (!sliderAnimationRunning) return;
        transform.localPosition = localPosition0;
        onRunSliderReturned();
    }

    public void runSliderAnimation() {
        sliderAnimationRunning = true;
        sliderAnimator.enabled = true;
        sliderAnimator.SetTrigger("SliderShotMove"); // запускает sliderShotMove
    }

    /**
     * ивент анимации выстрела: затвор вернулся вперёд
     */
    public void onRunSliderReturned() {
        sliderAnimator.enabled = false;
        completeMissedBackMove();
        sliderReturnedActions();
        sliderAnimationRunning = false;
    }
    
    /**
     * если Animator не прислал ивент отхода затвора, выполняет его действия позже:
     * иначе стреляная гильза остаётся в патроннике и пистолет не стреляет до передёргивания
     */
    private void completeMissedBackMove() {
        if (!sliderAnimationRunning || hasTriggeredPullEvent) return;
        Debug.LogWarning("[Slide] пропущен ивент отхода затвора, выброс гильзы выполнен с опозданием");
        sliderMovedBackActions(false);
    }

    /**
     * оттянул назад
     */
    public void onRunSliderMovedBack() {
        sliderMovedBackActions(false);
    }
	
    void Update () {
        moveSlideBySticker();

        if (OVRInput.GetDown(OVRInput.Button.One, OVRInput.Controller.RTouch)) setSlideUnLocked();
    }

    /**
     * двигать слайдер через стик
     */
    private void moveSlideBySticker() {
        if (sliderAnimationRunning) return;
        
        float down = stickDown();
        
        if (down > 0.05f) {
            rememberStickPeak();
            boxCollider.enabled = false;
            if (oneGrabTranslateTransformer) oneGrabTranslateTransformer.enabled = false;
            if (slideLockedFlag) {
                if (down > 0.8f) {//порог срабатывания выше, если стоим на задержке. диапазон 0-1
                    slideBackMove();
                }
            } else {
                // стик рулит — ручной кламп не трогаем
                slideBackMove();
            }
        } else {
            if (!hasTriggeredPullEvent) stickPeak = 0f;   // стик отпустили без передёргивания
            boxCollider.enabled = true;
            // ручное перетягивание — только кламп
            if (oneGrabTranslateTransformer) oneGrabTranslateTransformer.enabled = true;

            Vector3 currentLocal = transform.localPosition;
            float dz = currentLocal.z - localPosition0.z;
            dz = Mathf.Clamp(currentLocal.z - localPosition0.z, 0f, maxOffset);

            transform.localPosition = new Vector3(localPosition0.x, localPosition0.y, localPosition0.z + dz);
        }
        transform.localEulerAngles = localRotation0;
    }

    private float startZ;        // положение вперёд
    private float backZ;

    private void slideBackMove() {
        float z = Mathf.Lerp(startZ, backZ, stickDown());
        transform.localPosition = new Vector3(transform.localPosition.x, transform.localPosition.y, z);
    }

    /**
     * отклонение стика вниз, 0..1, где 1 = stickFullTravel и дальше
     */
    private float stickDown() {
        return Mathf.Clamp01(rawStickDown() / stickFullTravel);
    }

    /**
     * отклонение стика вниз, как его отдаёт OVRInput (после мёртвой зоны)
     */
    private float rawStickDown() {
        Vector2 stick = OVRInput.Get(OVRInput.Axis2D.PrimaryThumbstick, OVRInput.Controller.RTouch);
        return Mathf.Max(0f, -stick.y); // вниз = минус → делаем положительное значение
    }

    private void rememberStickPeak() {
        stickPeak = Mathf.Max(stickPeak, rawStickDown());
    }

    private bool hasTriggeredPullEvent = false;  // флаг, что затвор дёрнули назад
    private float slidePullThreshold = 0.0088f;  // насколько нужно оттянуть, чтобы считать, что затвор дёрнули
    private float slidePullShowСhamberThreshold = 0.006f;  // насколько нужно оттянуть, чтобы считать, что затвор дёрнули

    private void LateUpdate() {
        checkEmptyBackHold(); // проверяем показал ли патронник судье? (если надо)
        detectSlidePull(); // проверяем, было ли полное передёргивание
    }
    
    /**
     * если была команда судьей, вынял ли магазин и показал ли пустой патронник?
     */
    private void checkEmptyBackHold() {
        if (mainScript.competitionModeService.unloadAndShowClearCommandGiven && !pistolScript.isMagazineInPistol()) {
            if (!sliderAnimationRunning) {
                float dz = transform.localPosition.z - localPosition0.z;

                if (dz >= slidePullShowСhamberThreshold && !pistolScript.isRoundInChamber()) {
                    holdSlideTimer += Time.deltaTime;
                    
                    if (holdSlideTimer >= delayToShowEmptyChamber) {
                        mainScript.competitionModeService.sayHolsterCommand();
                        holdSlideTimer = 0f;
                    }
                } else {
                    holdSlideTimer = 0f;
                }
            }
        }
    }

    private void sliderMovedBackActions(bool manual) {
        // если затвор оттянули назад — запоминаем это
        if (!hasTriggeredPullEvent) {
            if (manual && isRackBounce()) return;
            hasTriggeredPullEvent = true;
            
            if (!sliderBackSound.isPlaying) {
                sliderBackSound.PlayOneShot(sliderBackSound.clip);
            }
            
            if (pistolScript.isRoundInChamber()) {
                ejectRound(manual); // выброс патрона
            }

            pistolScript.hammerDown = false;
            pistolScript.cockStriker();   // затвор взвёл ударник — курок снова «живой»
        } else if (slideLockedFlag) {
            // снятие с задержки при дотяжке назад
            if (slideLockedFlag && !pistolScript.shouldSliderLock()) {
                setSlideUnLocked();
            }
        }
    }

    /**
     * дребезг стика сразу после возврата затвора — не новое передёргивание
     */
    private bool isRackBounce() {
        return !hasTriggeredPullEvent && Time.time - lastReturnTime < rackCooldown;
    }

    private void setSlideLockedDelay() {
        slideLockedFlag = true;
        slideLockRangeMove(0.008f);
        oneGrabTranslateTransformer.Constraints.MinZ.Value = -0.0143f;
    }
    
    private void setSlideUnLocked() {
        slideLockedFlag = false;
        slideLockRangeMove(0);
        oneGrabTranslateTransformer.Constraints.MinZ.Value = -0.02058057f;
    }

    private void sliderReturnedActions() {
        // если затвор вернулся почти полностью вперёд — считаем передёргивание завершённым
        if (hasTriggeredPullEvent) {
            hasTriggeredPullEvent = false;
            lastReturnTime = Time.time;
            if (stickPeak > 0.05f) {
                Debug.Log($"[Slide] максимум стика вниз за передёргивание {stickPeak:F2}, полный ход затвора с {stickFullTravel:F2}");
            }
            stickPeak = 0f;
            
            if (!sliderReleaseSound.isPlaying) {
                sliderReleaseSound.PlayOneShot(sliderReleaseSound.clip);
            }
            
            tryMoveRoundToChamber(); // пробуем дослать патрон
        }
    }

    public void detectSlidePull() {
        checkSlideLock();
        
        if (!sliderAnimationRunning) {
            float dz = transform.localPosition.z - localPosition0.z;

            if (dz >= slidePullThreshold) {
                sliderMovedBackActions(true);
            }

            if (dz < returnedThreshold) {
                sliderReturnedActions();
            }
        }
    }
    
    /**
     * при ручном движении слайдера
     */
    private void checkSlideLock() {
        if (!sliderAnimationRunning && !slideLockedFlag && pistolScript.shouldSliderLock()) { // нахуа? если это же я чекаю в onSliderMovedBackAndLittleReturnEvent
            float dz = transform.localPosition.z - localPosition0.z;
            if (dz >= slidePullThreshold && !isRackBounce()) {
                pendingLock = true;
            }
        }
    }

    /**
     * ивент для анимации, когда слайдер ушел назад, и вернулся немного
     */
    public void onSliderMovedBackAndLittleReturnEvent() {
        completeMissedBackMove();
        if (!slideLockedFlag && pistolScript.shouldSliderLock()) {
            pendingLock = true;
        }
    }
    
    void FixedUpdate() {
        if (!pendingLock) return;
        pendingLock = false;
        slideLock();
    }

    public void slideLock() {
        sliderAnimator.enabled = false;
        sliderAnimationRunning = false;
        hasTriggeredPullEvent = true;
        setSlideLockedDelay();
    }
    
    private void slideLockRangeMove(float newLimit) {
        var connectedAnchorTemp = connectedAnchor;
        connectedAnchorTemp.z = localPosition0.z + newLimit;                  // или ca.x — по твоей оси
        configurableJoint.connectedAnchor = connectedAnchorTemp;

        var linearLimit = configurableJoint.linearLimit; 
        linearLimit.limit = newLimit; 
        configurableJoint.linearLimit = linearLimit; // ±half => окно [rear, rear+travel]
    }
    
    /**
     * цикл затвора завершён: не движется после выстрела, не на задержке, после передёргивания вернулся и дослал патрон.
     * Небольшой сдвиг без передёргивания (палец лежит на стике) выстрелу не мешает
     */
    public bool isInBattery() {
        return !sliderAnimationRunning && !slideLockedFlag && !hasTriggeredPullEvent;
    }

    /**
     * положение затвора для лога курка
     */
    public string describePosition() {
        float shiftMm = (transform.localPosition.z - localPosition0.z) * 1000f;
        return $"затвор сдвинут на {shiftMm:F1} из {maxOffset * 1000f:F0}, стик вниз {rawStickDown():F2}";
    }

    private void tryMoveRoundToChamber() {
        pistolScript.moveRoundFromMagazineToChamber();//пытаемся досылать патрон, если он есть
    }
    
    private void ejectRound(bool manual) {
        pistolScript.removeRoundFromChamber(manual);
    }
}
