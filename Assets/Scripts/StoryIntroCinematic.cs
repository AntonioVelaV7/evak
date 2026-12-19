using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Locomotion;

/// <summary>
/// Reproductor de cinemática narrativa inicial en VR (secuencia de imágenes en pantalla grande).
/// - Solo se reproduce al entrar por primera vez al juego en la sesión actual (se reinicia únicamente
///   al cerrar el juego por completo / salir de Play Mode y volver a entrar; NO se repite al morir
///   y respawnear ni al completar el juego y presionar Volver a intentar).
/// - Durante la cinemática: el jugador no puede moverse ni interactuar con nada (solo observar con la vista),
///   todo el audio del juego permanece silenciado y cada imagen se muestra durante 5 segundos seguida
///   del efecto de cerrar los ojos durante 2 segundos para cambiar a la siguiente imagen.
/// </summary>
[DefaultExecutionOrder(-30000)]
[DisallowMultipleComponent]
public class StoryIntroCinematic : MonoBehaviour
{
    private static bool s_hasPlayedThisSession = false;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetSessionStateOnApplicationBoot()
    {
        s_hasPlayedThisSession = false;
        if (AudioListener.pause)
        {
            AudioListener.pause = false;
        }
    }

    [Header("Configuración de Sesión")]
    [Tooltip("Si está activo, la cinemática solo aparece la primera vez que se entra al juego (no al morir ni al reintentar tras ganar).")]
    [SerializeField]
    private bool playOnlyOnFirstEntryPerSession = true;

    [Header("Secuencia de Imágenes (Orden 1 -> 5)")]
    [Tooltip("Imágenes de la historia en orden secuencial (Assets/images/1 .. 5).")]
    [SerializeField]
    private Sprite[] storySlides;

    [Tooltip("Segundos que cada imagen permanece visible con los ojos abiertos.")]
    [Range(1f, 20f)]
    [SerializeField]
    private float slideDisplayDuration = 5.0f;

    [Tooltip("Segundos que dura el cierre y apertura de ojos entre cada imagen.")]
    [Range(0.5f, 6f)]
    [SerializeField]
    private float eyeCloseTransitionDuration = 2.0f;

    [Header("Audio durante la Cinemática")]
    [Tooltip("Silencia por completo todo el audio del juego mientras dura la cinemática.")]
    [SerializeField]
    private bool silenceGameAudioDuringCinematic = true;

    [Tooltip("AudioSource opcional reservado para cuando en un futuro se añada música o narración a la cinemática (ignora la pausa del AudioListener).")]
    [SerializeField]
    private AudioSource optionalCinematicAudioSource;

    [Tooltip("AudioClip opcional para el futuro sonido de la cinemática.")]
    [SerializeField]
    private AudioClip optionalCinematicAudioClip;

    [Range(0f, 1f)]
    [SerializeField]
    private float optionalCinematicVolume = 0.85f;

    [Header("Pantalla Grande VR (World Space)")]
    [Tooltip("Canvas World Space de la pantalla grande donde se proyectan las imágenes.")]
    [SerializeField]
    private Canvas cinematicCanvas;

    [Tooltip("Marco exterior de la pantalla grande.")]
    [SerializeField]
    private RectTransform screenFrameRect;

    [Tooltip("Componente Image donde se muestran las imágenes 1 a 5.")]
    [SerializeField]
    private Image slideDisplayImage;

    [Tooltip("Distancia en metros frente a la posición inicial del jugador.")]
    [Range(1.1f, 3.0f)]
    [SerializeField]
    private float screenDistance = 1.78f;

    [Tooltip("Tamaño máximo (ancho x alto en metros) de la pantalla grande respetando la proporción exacta de cada imagen.")]
    [SerializeField]
    private Vector2 maxScreenSizeMeters = new Vector2(2.56f, 1.46f);

    [Tooltip("Ajuste vertical en metros respecto a la altura de los ojos del jugador.")]
    [Range(-0.3f, 0.3f)]
    [SerializeField]
    private float screenVerticalOffset = 0.02f;

    [Header("Referencias del Jugador y HUD")]
    [Tooltip("Referencia a PlayerSmokeHealthHUD (se autodetecta si está vacía).")]
    [SerializeField]
    private PlayerSmokeHealthHUD playerHealthHud;

    [Tooltip("Transform raíz del XR Origin del jugador (se autodetecta si está vacío).")]
    [SerializeField]
    private Transform xrOriginTransform;

    [Tooltip("Cámara principal VR del jugador (se autodetecta si está vacía).")]
    [SerializeField]
    private Camera playerCamera;

    [Header("Estado en Tiempo de Ejecución (Solo Lectura)")]
    [SerializeField]
    private bool isPlayingCinematic = false;

    [SerializeField]
    private int currentSlideIndex = -1;

    [SerializeField]
    private float currentEyeCloseAmount = 0f;

    private const float CanvasWorldScale = 0.001f;
    private const float FramePaddingPixels = 28f;

    private bool gameplayRevealedBehindClosedEyes = false;
    private bool mutedAudioByCinematic = false;
    private bool initialScreenPoseLocked = false;
    private Coroutine sequenceCoroutine;

    private Behaviour[] allCandidateLockBehaviours;
    private LineRenderer[] allCandidateLineRenderers;
    private readonly HashSet<Behaviour> lockedBehaviours = new HashSet<Behaviour>();
    private readonly HashSet<LineRenderer> lockedLineRenderers = new HashSet<LineRenderer>();

    /// <summary>True mientras la cinemática inicial se está reproduciendo.</summary>
    public bool IsPlayingCinematic => isPlayingCinematic;

    /// <summary>True durante la fase en la que la pantalla de cine sigue activa ocultando el HUD del juego.</summary>
    public bool IsHidingGameplayWorld => isPlayingCinematic && !gameplayRevealedBehindClosedEyes;

    /// <summary>Cantidad actual de cierre de ojos (0 = abiertos, 1 = completamente cerrados).</summary>
    public float CurrentEyeCloseAmount => currentEyeCloseAmount;

    /// <summary>True si la cinemática ya se reprodujo en esta sesión de ejecución.</summary>
    public static bool HasPlayedThisSession => s_hasPlayedThisSession;

    private void Awake()
    {
        ResolveReferences();

        if (!Application.isPlaying)
        {
            SetScreenVisible(false);
            return;
        }

        List<Sprite> validSlides = GetValidSlides();
        bool shouldPlay = validSlides.Count > 0 && (!playOnlyOnFirstEntryPerSession || !s_hasPlayedThisSession);

        if (!shouldPlay)
        {
            isPlayingCinematic = false;
            gameplayRevealedBehindClosedEyes = true;
            currentEyeCloseAmount = 0f;
            SetScreenVisible(false);
            return;
        }

        // Marcar reproducida en esta sesión inmediatamente para que ni muertes ni reintentos la repitan
        s_hasPlayedThisSession = true;
        isPlayingCinematic = true;
        gameplayRevealedBehindClosedEyes = false;
        currentSlideIndex = 0;
        currentEyeCloseAmount = 0f;
        initialScreenPoseLocked = false;

        if (silenceGameAudioDuringCinematic)
        {
            AudioListener.pause = true;
            mutedAudioByCinematic = true;
        }

        StartOptionalCinematicAudio();

        EnsureScreenHierarchy();
        ApplySlideToScreen(validSlides[0]);
        SetScreenVisible(true);
        PositionScreenInFrontOfSpawn();
        CachePlayerLockCandidates();
        EnforcePlayerObservationOnlyLock();

        if (playerHealthHud != null)
        {
            playerHealthHud.SetStoryCinematicEyeClose(true, 0f);
        }
    }

    private void Start()
    {
        if (!Application.isPlaying || !isPlayingCinematic)
        {
            return;
        }

        ResolveReferences();
        PositionScreenInFrontOfSpawn();
        initialScreenPoseLocked = true;
        CachePlayerLockCandidates();
        EnforcePlayerObservationOnlyLock();

        if (playerHealthHud != null)
        {
            playerHealthHud.PrepareForActiveStoryCinematic();
            playerHealthHud.SetStoryCinematicEyeClose(true, 0f);
        }

        if (sequenceCoroutine != null)
        {
            StopCoroutine(sequenceCoroutine);
        }
        sequenceCoroutine = StartCoroutine(PlaySequenceCoroutine());
    }

    private void Update()
    {
        if (!Application.isPlaying || !isPlayingCinematic)
        {
            return;
        }

        // Mantener bloqueados todos los interactores, rayos y locomoción durante toda la cinemática
        EnforcePlayerObservationOnlyLock();

        if (silenceGameAudioDuringCinematic && !gameplayRevealedBehindClosedEyes && !AudioListener.pause)
        {
            AudioListener.pause = true;
            mutedAudioByCinematic = true;
        }
    }

    private void OnDisable()
    {
        if (sequenceCoroutine != null)
        {
            StopCoroutine(sequenceCoroutine);
            sequenceCoroutine = null;
        }

        RestoreGameAudio();
        RestorePlayerInteractionAndLocomotion();

        if (playerHealthHud != null && Application.isPlaying)
        {
            playerHealthHud.SetStoryCinematicEyeClose(false, 0f);
        }

        isPlayingCinematic = false;
        currentEyeCloseAmount = 0f;
    }

    private void OnDestroy()
    {
        RestoreGameAudio();
        RestorePlayerInteractionAndLocomotion();
    }

    private IEnumerator PlaySequenceCoroutine()
    {
        List<Sprite> validSlides = GetValidSlides();
        if (validSlides.Count == 0)
        {
            FinishCinematicImmediate();
            yield break;
        }

        float displaySeconds = Mathf.Max(0.5f, slideDisplayDuration);
        float blinkSeconds = Mathf.Max(0.4f, eyeCloseTransitionDuration);

        // Distribución natural dentro de los 2.0 segundos de cierre de ojos:
        // 32.5% cerrando párpados (0.65s) -> 35% ojos 100% cerrados en oscuridad total donde cambia la imagen (0.70s) -> 32.5% abriendo párpados (0.65s)
        float closeEndNorm = 0.325f;
        float openStartNorm = 0.675f;

        for (int i = 0; i < validSlides.Count; i++)
        {
            currentSlideIndex = i;
            ApplySlideToScreen(validSlides[i]);
            if (!initialScreenPoseLocked)
            {
                PositionScreenInFrontOfSpawn();
                initialScreenPoseLocked = true;
            }

            // 1. Mostrar la imagen actual durante 5 segundos con los ojos completamente abiertos
            currentEyeCloseAmount = 0f;
            if (playerHealthHud != null)
            {
                playerHealthHud.SetStoryCinematicEyeClose(true, 0f);
            }

            float viewElapsed = 0f;
            while (viewElapsed < displaySeconds)
            {
                yield return null;
                viewElapsed += Mathf.Min(Time.unscaledDeltaTime, 0.1f);
                currentEyeCloseAmount = 0f;
                if (playerHealthHud != null)
                {
                    playerHealthHud.SetStoryCinematicEyeClose(true, 0f);
                }
            }

            // 2. Cerrar los ojos durante 2 segundos y, en plena oscuridad, pasar a la siguiente imagen (o iniciar el juego tras la 5.ª)
            bool swappedAtMidpoint = false;
            float blinkElapsed = 0f;

            while (blinkElapsed < blinkSeconds)
            {
                yield return null;
                blinkElapsed += Mathf.Min(Time.unscaledDeltaTime, 0.1f);
                float norm = Mathf.Clamp01(blinkElapsed / blinkSeconds);

                if (norm < closeEndNorm)
                {
                    float tClose = Mathf.Clamp01(norm / closeEndNorm);
                    currentEyeCloseAmount = Mathf.SmoothStep(0f, 1f, tClose);
                }
                else if (norm <= openStartNorm)
                {
                    currentEyeCloseAmount = 1f;

                    if (!swappedAtMidpoint && norm >= 0.50f)
                    {
                        swappedAtMidpoint = true;
                        bool isLastSlide = (i == validSlides.Count - 1);
                        if (!isLastSlide)
                        {
                            ApplySlideToScreen(validSlides[i + 1]);
                        }
                        else
                        {
                            RevealGameWorldBehindClosedEyes();
                        }
                    }
                }
                else
                {
                    if (!swappedAtMidpoint)
                    {
                        swappedAtMidpoint = true;
                        bool isLastSlide = (i == validSlides.Count - 1);
                        if (!isLastSlide)
                        {
                            ApplySlideToScreen(validSlides[i + 1]);
                        }
                        else
                        {
                            RevealGameWorldBehindClosedEyes();
                        }
                    }

                    float tOpen = Mathf.Clamp01((norm - openStartNorm) / (1f - openStartNorm));
                    currentEyeCloseAmount = Mathf.SmoothStep(1f, 0f, tOpen);
                }

                if (playerHealthHud != null)
                {
                    playerHealthHud.SetStoryCinematicEyeClose(true, currentEyeCloseAmount);
                }
            }
        }

        FinishCinematicImmediate();
    }

    private void RevealGameWorldBehindClosedEyes()
    {
        gameplayRevealedBehindClosedEyes = true;
        SetScreenVisible(false);
        StopOptionalCinematicAudio();
        RestoreGameAudio();

        if (playerHealthHud != null)
        {
            playerHealthHud.OnStoryCinematicRevealWorldBehindClosedEyes();
        }
    }

    private void FinishCinematicImmediate()
    {
        if (!gameplayRevealedBehindClosedEyes)
        {
            RevealGameWorldBehindClosedEyes();
        }

        currentEyeCloseAmount = 0f;
        isPlayingCinematic = false;
        sequenceCoroutine = null;

        RestorePlayerInteractionAndLocomotion();

        if (playerHealthHud != null)
        {
            playerHealthHud.SetStoryCinematicEyeClose(false, 0f);
            playerHealthHud.OnStoryCinematicFinished();
        }

        Debug.Log("[StoryIntroCinematic] Cinemática inicial completada (5 imágenes). Comenzando experiencia de juego.");
    }

    private List<Sprite> GetValidSlides()
    {
        var list = new List<Sprite>(5);
        if (storySlides != null)
        {
            for (int i = 0; i < storySlides.Length; i++)
            {
                if (storySlides[i] != null)
                {
                    list.Add(storySlides[i]);
                }
            }
        }
        return list;
    }

    private void ResolveReferences()
    {
        if (playerHealthHud == null)
        {
            playerHealthHud = Object.FindFirstObjectByType<PlayerSmokeHealthHUD>();
        }

        if (xrOriginTransform == null)
        {
            GameObject xrObj = GameObject.Find("XR Origin Hands (XR Rig)");
            if (xrObj != null)
            {
                xrOriginTransform = xrObj.transform;
            }
        }

        if (playerCamera == null)
        {
            playerCamera = Camera.main;
        }

        if (cinematicCanvas == null)
        {
            cinematicCanvas = GetComponent<Canvas>();
            if (cinematicCanvas == null)
            {
                GameObject existing = GameObject.Find("StoryIntroCinematicVRCanvas");
                if (existing != null)
                {
                    cinematicCanvas = existing.GetComponent<Canvas>();
                }
            }
        }

        if (cinematicCanvas != null)
        {
            if (screenFrameRect == null)
            {
                Transform frameTr = cinematicCanvas.transform.Find("CinemaScreenFrame");
                if (frameTr != null)
                {
                    screenFrameRect = frameTr.GetComponent<RectTransform>();
                }
            }

            if (slideDisplayImage == null && screenFrameRect != null)
            {
                Transform slideTr = screenFrameRect.Find("CinemaScreenMatte/SlideDisplayImage");
                if (slideTr != null)
                {
                    slideDisplayImage = slideTr.GetComponent<Image>();
                }
            }
        }
    }

    private void EnsureScreenHierarchy()
    {
        if (cinematicCanvas == null)
        {
            GameObject canvasGo = new GameObject("StoryIntroCinematicVRCanvas", typeof(RectTransform), typeof(Canvas));
            cinematicCanvas = canvasGo.GetComponent<Canvas>();
        }

        cinematicCanvas.renderMode = RenderMode.WorldSpace;
        cinematicCanvas.sortingOrder = 60;

        RectTransform canvasRect = cinematicCanvas.GetComponent<RectTransform>();
        canvasRect.localScale = new Vector3(CanvasWorldScale, CanvasWorldScale, CanvasWorldScale);
        canvasRect.sizeDelta = new Vector2(maxScreenSizeMeters.x / CanvasWorldScale, maxScreenSizeMeters.y / CanvasWorldScale);

        if (screenFrameRect == null)
        {
            Transform existingFrame = cinematicCanvas.transform.Find("CinemaScreenFrame");
            if (existingFrame != null)
            {
                screenFrameRect = existingFrame.GetComponent<RectTransform>();
            }
            else
            {
                GameObject frameGo = new GameObject("CinemaScreenFrame", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                frameGo.transform.SetParent(cinematicCanvas.transform, false);
                screenFrameRect = frameGo.GetComponent<RectTransform>();
                Image frameImg = frameGo.GetComponent<Image>();
                frameImg.raycastTarget = false;
                frameImg.color = new Color(0.09f, 0.09f, 0.11f, 0.98f);
            }
        }

        Transform matteTr = screenFrameRect.Find("CinemaScreenMatte");
        RectTransform matteRect;
        if (matteTr == null)
        {
            GameObject matteGo = new GameObject("CinemaScreenMatte", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            matteGo.transform.SetParent(screenFrameRect, false);
            matteRect = matteGo.GetComponent<RectTransform>();
            Image matteImg = matteGo.GetComponent<Image>();
            matteImg.raycastTarget = false;
            matteImg.color = Color.black;
        }
        else
        {
            matteRect = matteTr.GetComponent<RectTransform>();
        }

        matteRect.anchorMin = Vector2.zero;
        matteRect.anchorMax = Vector2.one;
        matteRect.offsetMin = new Vector2(FramePaddingPixels * 0.5f, FramePaddingPixels * 0.5f);
        matteRect.offsetMax = new Vector2(-FramePaddingPixels * 0.5f, -FramePaddingPixels * 0.5f);

        if (slideDisplayImage == null)
        {
            Transform slideTr = matteRect.Find("SlideDisplayImage");
            if (slideTr != null)
            {
                slideDisplayImage = slideTr.GetComponent<Image>();
            }
            else
            {
                GameObject slideGo = new GameObject("SlideDisplayImage", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                slideGo.transform.SetParent(matteRect, false);
                slideDisplayImage = slideGo.GetComponent<Image>();
            }
        }

        RectTransform slideRect = slideDisplayImage.GetComponent<RectTransform>();
        slideRect.anchorMin = Vector2.zero;
        slideRect.anchorMax = Vector2.one;
        slideRect.offsetMin = Vector2.zero;
        slideRect.offsetMax = Vector2.zero;

        slideDisplayImage.raycastTarget = false;
        slideDisplayImage.preserveAspect = true;
        slideDisplayImage.color = Color.white;
    }

    private void ApplySlideToScreen(Sprite slide)
    {
        EnsureScreenHierarchy();
        if (slide == null || slideDisplayImage == null)
        {
            return;
        }

        slideDisplayImage.sprite = slide;

        float maxW = Mathf.Max(1.0f, maxScreenSizeMeters.x) / CanvasWorldScale;
        float maxH = Mathf.Max(0.6f, maxScreenSizeMeters.y) / CanvasWorldScale;

        float aspect = slide.rect.height > 1f ? (slide.rect.width / slide.rect.height) : (16f / 9f);
        float fitW = maxW;
        float fitH = fitW / aspect;

        if (fitH > maxH)
        {
            fitH = maxH;
            fitW = fitH * aspect;
        }

        RectTransform canvasRect = cinematicCanvas.GetComponent<RectTransform>();
        Vector2 totalSize = new Vector2(fitW + FramePaddingPixels, fitH + FramePaddingPixels);
        canvasRect.sizeDelta = totalSize;

        if (screenFrameRect != null)
        {
            screenFrameRect.anchorMin = new Vector2(0.5f, 0.5f);
            screenFrameRect.anchorMax = new Vector2(0.5f, 0.5f);
            screenFrameRect.pivot = new Vector2(0.5f, 0.5f);
            screenFrameRect.anchoredPosition = Vector2.zero;
            screenFrameRect.sizeDelta = totalSize;
        }
    }

    private void PositionScreenInFrontOfSpawn()
    {
        if (cinematicCanvas == null)
        {
            return;
        }

        Vector3 eyePos;
        Vector3 forwardDir;

        if (playerCamera != null)
        {
            eyePos = playerCamera.transform.position;
            if (xrOriginTransform != null && (eyePos.y - xrOriginTransform.position.y) < 0.45f)
            {
                eyePos.y = xrOriginTransform.position.y + 1.36144f;
            }
        }
        else if (xrOriginTransform != null)
        {
            eyePos = xrOriginTransform.position + Vector3.up * 1.36144f;
        }
        else
        {
            eyePos = new Vector3(-3.50f, 1.36144f, 2.80f);
        }

        if (xrOriginTransform != null)
        {
            forwardDir = xrOriginTransform.forward;
        }
        else if (playerCamera != null)
        {
            forwardDir = playerCamera.transform.forward;
        }
        else
        {
            forwardDir = Vector3.back;
        }

        forwardDir.y = 0f;
        if (forwardDir.sqrMagnitude < 0.001f)
        {
            forwardDir = Vector3.back;
        }
        forwardDir.Normalize();

        Vector3 targetPos = eyePos + forwardDir * screenDistance;
        targetPos.y = eyePos.y + screenVerticalOffset;
        Quaternion targetRot = Quaternion.LookRotation(forwardDir, Vector3.up);

        cinematicCanvas.transform.SetPositionAndRotation(targetPos, targetRot);
    }

    private void SetScreenVisible(bool visible)
    {
        if (cinematicCanvas == null)
        {
            return;
        }

        for (int i = 0; i < cinematicCanvas.transform.childCount; i++)
        {
            Transform child = cinematicCanvas.transform.GetChild(i);
            if (child != null && child.gameObject.activeSelf != visible)
            {
                child.gameObject.SetActive(visible);
            }
        }

        if (cinematicCanvas.enabled != visible)
        {
            cinematicCanvas.enabled = visible;
        }
    }

    private void CachePlayerLockCandidates()
    {
        if (xrOriginTransform == null)
        {
            return;
        }

        Behaviour[] allBehaviours = xrOriginTransform.GetComponentsInChildren<Behaviour>(true);
        var filtered = new List<Behaviour>(32);

        for (int i = 0; i < allBehaviours.Length; i++)
        {
            Behaviour b = allBehaviours[i];
            if (b == null)
            {
                continue;
            }

            string typeName = b.GetType().Name;

            // Bloquear todos los interactores XR, gestores de acciones de mandos, rayos visuales y locomoción/giro
            // dejando intactos Camera, TrackedPoseDriver y XROrigin para que el jugador pueda observar libremente.
            bool shouldLock = b is XRBaseInteractor
                || (b is LocomotionProvider && !typeName.Contains("Gravity"))
                || typeName == "ControllerInputActionManager"
                || typeName == "XRInteractorLineVisual"
                || typeName == "CurveVisualController";

            if (shouldLock)
            {
                filtered.Add(b);
            }
        }

        allCandidateLockBehaviours = filtered.ToArray();
        allCandidateLineRenderers = xrOriginTransform.GetComponentsInChildren<LineRenderer>(true);
    }

    private void EnforcePlayerObservationOnlyLock()
    {
        if (allCandidateLockBehaviours == null)
        {
            CachePlayerLockCandidates();
        }

        if (allCandidateLockBehaviours != null)
        {
            for (int i = 0; i < allCandidateLockBehaviours.Length; i++)
            {
                Behaviour b = allCandidateLockBehaviours[i];
                if (b != null && b.enabled)
                {
                    lockedBehaviours.Add(b);
                    b.enabled = false;
                }
            }
        }

        if (allCandidateLineRenderers != null)
        {
            for (int i = 0; i < allCandidateLineRenderers.Length; i++)
            {
                LineRenderer lr = allCandidateLineRenderers[i];
                if (lr != null && lr.enabled)
                {
                    lockedLineRenderers.Add(lr);
                    lr.enabled = false;
                }
            }
        }
    }

    private void RestorePlayerInteractionAndLocomotion()
    {
        foreach (Behaviour b in lockedBehaviours)
        {
            if (b != null)
            {
                b.enabled = true;
            }
        }
        lockedBehaviours.Clear();

        foreach (LineRenderer lr in lockedLineRenderers)
        {
            if (lr != null)
            {
                lr.enabled = true;
            }
        }
        lockedLineRenderers.Clear();
    }

    private void StartOptionalCinematicAudio()
    {
        if (optionalCinematicAudioClip == null)
        {
            return;
        }

        if (optionalCinematicAudioSource == null)
        {
            optionalCinematicAudioSource = GetComponent<AudioSource>();
            if (optionalCinematicAudioSource == null)
            {
                optionalCinematicAudioSource = gameObject.AddComponent<AudioSource>();
            }
        }

        optionalCinematicAudioSource.playOnAwake = false;
        optionalCinematicAudioSource.spatialBlend = 0f;
        optionalCinematicAudioSource.ignoreListenerPause = true;
        optionalCinematicAudioSource.ignoreListenerVolume = true;
        optionalCinematicAudioSource.volume = optionalCinematicVolume;
        optionalCinematicAudioSource.clip = optionalCinematicAudioClip;
        optionalCinematicAudioSource.Play();
    }

    private void StopOptionalCinematicAudio()
    {
        if (optionalCinematicAudioSource != null && optionalCinematicAudioSource.isPlaying)
        {
            optionalCinematicAudioSource.Stop();
        }
    }

    private void RestoreGameAudio()
    {
        if (mutedAudioByCinematic)
        {
            AudioListener.pause = false;
            mutedAudioByCinematic = false;
        }
    }
}
