using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

[System.Serializable]
public class GrabSnapMapping
{
    public string Name;
    public GameObject GrabbableObject;
    public GameObject GhostTargetObject;

    [HideInInspector] public Vector3 InitialPosition;
    [HideInInspector] public Quaternion InitialRotation;
    [HideInInspector] public bool IsInsideTargetCollider;
}

[System.Serializable]
public class SequenceAnimation
{
    public string animationName = "Describe Animation Here";
    public Animator targetAnimator;
    public string triggerName;
    public float animationDuration = 2.0f;
}

[RequireComponent(typeof(SequenceHandler))]
public class SequenceHelperFunctions : MonoBehaviour
{
    public static SequenceHelperFunctions instance;
    [SerializeField] SequenceHandler handler;

    [Header("Audio Sources")]
    [SerializeField] AudioSource BG_Audio;
    [SerializeField] AudioSource Voice_Audio;
    [SerializeField] private Coroutine currentAudioCoroutine;

    [Header("Animations Configurations")]
    public List<SequenceAnimation> sequenceAnimations = new List<SequenceAnimation>();

    [Space(4)]
    [Header("Fade Controller")]
    [SerializeField] GameObject _fadeobj;
    [SerializeField] Material fadeMaterial;
    [SerializeField] float fadeDuration = 1f;

    [Space(4)]
    [Header("Player")]
    [SerializeField] GameObject player;
    [SerializeField] private Transform _nextPlayerTransform;

    [Space(4)]
    [Header("Canvas")]
    [SerializeField] GameObject UI_Canvas;
    [SerializeField] TextMeshProUGUI TitleText;
    [SerializeField] private string titleString;
    [SerializeField] TextMeshProUGUI DescriptionText;
    [SerializeField] private string desString;
    [SerializeField] TextMeshProUGUI ProgressText;
    [SerializeField] private Transform _nextCanvasTransform;

    public Button nextButton, previousButton;

    [Header("Highlighter")]
    [SerializeField] Material transparentMaterial;
    public bool _isTransparent;
    private Coroutine transparencyCoroutine;

    private Dictionary<Renderer, Material[]> originalMaterialsDict = new Dictionary<Renderer, Material[]>();

    [Header("Controller")]
    public GameObject currentTarget;

    [Header("PPE Management")]
    private Dictionary<GameObject, Vector3> ppeInitialPositions = new Dictionary<GameObject, Vector3>();
    private Dictionary<GameObject, Quaternion> ppeInitialRotations = new Dictionary<GameObject, Quaternion>();
    private bool isInsidePPEZone = false;
    public GameObject ppeObjectToEnable;

    [Header("Multi-Object Grab Logic")]
    public List<GrabSnapMapping> multiGrabMappings = new List<GrabSnapMapping>();

    private void Awake()
    {
        if (instance == null) instance = this;
    }

    private void Start()
    {
        handler = this.GetComponent<SequenceHandler>();
        if (BG_Audio != null) { BG_Audio.Play(); }
        RegisterAllMultiGrabObjects();
    }

    #region Multi-Object Grab & Snap Logic

    public void RegisterAllMultiGrabObjects()
    {
        foreach (var mapping in multiGrabMappings)
        {
            if (mapping.GrabbableObject != null)
            {
                mapping.InitialPosition = mapping.GrabbableObject.transform.position;
                mapping.InitialRotation = mapping.GrabbableObject.transform.rotation;
                mapping.IsInsideTargetCollider = false;
            }
        }
    }

    public void SetMultiDropZoneStatus(GameObject grabbedObj, bool isInside)
    {
        GrabSnapMapping mapping = multiGrabMappings.Find(m => m.GrabbableObject == grabbedObj);
        if (mapping != null) mapping.IsInsideTargetCollider = isInside;
    }

    /*public void OnMultiObjectDropped(SelectExitEventArgs args)
    {
        GameObject droppedObj = args.interactableObject.transform.gameObject;
        GrabSnapMapping mapping = multiGrabMappings.Find(m => m.GrabbableObject == droppedObj);

        if (mapping == null) return;

        // FIXED: The success logic vs Reset logic is now handled perfectly here.
        if (mapping.IsInsideTargetCollider)
        {
            // --- SUCCESS FLOW (Instant Placement) ---

            // 1. Make highlight object solid and KEEP it active
            if (mapping.GhostTargetObject != null)
            {
                mapping.GhostTargetObject.SetActive(true);
                RemoveSafeGhostHighlight(mapping.GhostTargetObject);
            }

            // 2. Disable the grabbed object completely
            droppedObj.SetActive(false);

            // 3. UI Updates & Task Complete
            if (ASM340_Controller.instance != null)
            {
                if (ASM340_Controller.instance.methodPanel != null) ASM340_Controller.instance.methodPanel.SetActive(false);
                if (ASM340_Controller.instance.readingsPanel != null) ASM340_Controller.instance.readingsPanel.SetActive(true);
            }

            handler.TaskCompleted();
        }
        else
        {
            // --- WRONG PLACEMENT FLOW (Reset) ---

            // Turn off highlight
            if (mapping.GhostTargetObject != null)
            {
                RemoveSafeGhostHighlight(mapping.GhostTargetObject);
                mapping.GhostTargetObject.SetActive(false);
            }

            // Reset Position
            droppedObj.transform.position = mapping.InitialPosition;
            droppedObj.transform.rotation = mapping.InitialRotation;

            if (ASM340_Controller.instance != null && ASM340_Controller.instance.readingsPanel != null)
            {
                ASM340_Controller.instance.readingsPanel.SetActive(false);
            }

            Rigidbody rb = droppedObj.GetComponent<Rigidbody>();
            if (rb != null)
            {
                rb.linearVelocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;
            }
        }
    }*/

    private void ApplySafeGhostHighlight(GameObject target)
    {
        Renderer[] renderers = target.GetComponentsInChildren<Renderer>();
        foreach (Renderer r in renderers)
        {
            if (!originalMaterialsDict.ContainsKey(r))
                originalMaterialsDict[r] = r.materials;

            Material[] ghostMats = new Material[r.materials.Length];
            for (int i = 0; i < ghostMats.Length; i++) ghostMats[i] = transparentMaterial;
            r.materials = ghostMats;
        }
    }

    private void RemoveSafeGhostHighlight(GameObject target)
    {
        Renderer[] renderers = target.GetComponentsInChildren<Renderer>();
        foreach (Renderer r in renderers)
        {
            if (originalMaterialsDict.ContainsKey(r))
            {
                r.materials = originalMaterialsDict[r];
            }
        }
    }

    #endregion

    public void ButtonOnIsSelected(Button button)
    {
        Color color;
        ColorUtility.TryParseHtmlString("#56BA1F", out color);
        button.image.color = color;
    }

    public void OnObjectPlaced()
    {
        handler.TaskCompleted();
        StopTransparentEffect();
    }

    public void OnSelectObject()
    {
        Ray ray = new Ray(transform.position, transform.forward);
        if (Physics.Raycast(ray, out RaycastHit hit))
        {
            ApplySequenceOnHover(hit.collider.gameObject);
        }
    }

    public void ApplySequenceOnHover(GameObject obj)
    {
        UI_Canvas.SetActive(true);
    }

    #region PPE Logic
    public void RegisterPPE(GameObject ppeObj)
    {
        if (!ppeInitialPositions.ContainsKey(ppeObj))
        {
            ppeInitialPositions.Add(ppeObj, ppeObj.transform.position);
            ppeInitialRotations.Add(ppeObj, ppeObj.transform.rotation);
        }
    }
    public void SetPPEZoneStatus(bool inside) => isInsidePPEZone = inside;

    #endregion

    #region Audio Logic
    public void BGAudioCall(AudioClip clip) { BG_Audio.clip = clip; BG_Audio.Play(); }
    public void BGAudioStop() => BG_Audio.Stop();
    public void SetBGVolume(float vol) => BG_Audio.volume = vol;
    public void VoiceOverCall(AudioClip clip)
    {
        clip = AluminiumPlant.Content.Voice.Resolve(clip);
        if (AluminiumPlant.Practice.PracticeSession.HoldVoice(clip)) return;   // Practice: narration only on hint
        Voice_Audio.clip = clip; Voice_Audio.Play();
    }

    public void PlayAudio_TriggerOnComplete(AudioClip clip) { if (clip != null) StartCoroutine(PlayAudioWhenReady(AluminiumPlant.Content.Voice.Resolve(clip))); }
    private IEnumerator PlayAudioWhenReady(AudioClip clip)
    {
        if (AluminiumPlant.Practice.PracticeSession.HoldVoice(clip)) { yield return new WaitForSeconds(0.5f); handler.TaskCompleted(); yield break; }
        Voice_Audio.clip = clip; yield return null; Voice_Audio.Play();
        yield return new WaitUntil(() => Voice_Audio.isPlaying);
        yield return new WaitForSeconds(Voice_Audio.clip.length + 1.5f);
        handler.TaskCompleted();
    }

    public void PlayAudio_WithoutNextTask(AudioClip clip) { if (clip != null) StartCoroutine(PlayAudioWhenReady_WithoutNextTask(AluminiumPlant.Content.Voice.Resolve(clip))); }
    private IEnumerator PlayAudioWhenReady_WithoutNextTask(AudioClip clip)
    {
        if (AluminiumPlant.Practice.PracticeSession.HoldVoice(clip)) { yield return new WaitForSeconds(0.5f); handler.CurrentTaskCompleted(); yield break; }
        Voice_Audio.clip = clip; yield return null; Voice_Audio.Play();
        yield return new WaitUntil(() => Voice_Audio.isPlaying);
        yield return new WaitForSeconds(Voice_Audio.clip.length + 1.5f);
        handler.CurrentTaskCompleted();
    }
    #endregion

    #region Animation Logic
    public void PlayAnimation_TriggerOnComplete(int animIndex)
    {
        if (animIndex >= 0 && animIndex < sequenceAnimations.Count)
            StartCoroutine(AnimationRoutine(sequenceAnimations[animIndex], true));
    }

    public void PlayAnimation_WithoutNextTask(int animIndex)
    {
        if (animIndex >= 0 && animIndex < sequenceAnimations.Count)
            StartCoroutine(AnimationRoutine(sequenceAnimations[animIndex], false));
    }

    private IEnumerator AnimationRoutine(SequenceAnimation animData, bool completeTaskAndMoveNext)
    {
        if (animData.targetAnimator != null && !string.IsNullOrEmpty(animData.triggerName))
            animData.targetAnimator.SetTrigger(animData.triggerName);

        yield return new WaitForSeconds(animData.animationDuration);

        if (completeTaskAndMoveNext) handler.TaskCompleted();
        else handler.CurrentTaskCompleted();
    }
    #endregion

    #region Pick list (free-order checklist, e.g. PPE: wear every item in any order)
    [System.Serializable]
    public class PickListItem
    {
        [Tooltip("English name (hint checklist and wrong-pick message; translated automatically)")] public string itemName;
        [Tooltip("English name shown in the completion checklist")] public string completionName;
        [Tooltip("Every object that counts as this item (the item and its copies on the shelf)")] public GameObject[] pickObjects;
        [Tooltip("Object shown on the worker when the item is picked")] public GameObject wornObject;
        [Tooltip("Narration of the item (spoken by the Practice hint)")] public AudioClip voice;
        [HideInInspector] public bool done;
    }

    [Header("Pick List (free order)")]
    public List<PickListItem> pickList = new List<PickListItem>();
    [SerializeField] string pickListProgressFormat = "Worn {0} of {1}";
    [Tooltip("Completion checklist: rows are created here from the row prefab")]
    [SerializeField] Transform pickChecklistContainer;
    [SerializeField] GameObject pickChecklistRowPrefab;
    private string pickTitle, pickDescription;
    private bool pickListActive;
    private Coroutine pickWarning;

    public int PickListCount { get { return pickList.Count; } }
    public bool PickListItemIsDone(int i) { return i >= 0 && i < pickList.Count && pickList[i].done; }
    public string PickListItemName(int i) { return pickList[i].itemName; }
    public bool PickListActive { get { return pickListActive; } }

    /// <summary>Starts the pick list: every item can be picked in any order; the task completes when all are done.</summary>
    public void StartPickList(string title)
    {
        pickTitle = title;
        pickListActive = true;
        foreach (var it in pickList)
        {
            it.done = false;
            if (it.pickObjects != null) foreach (var o in it.pickObjects) EnableInteractable(o);
        }
        RefreshPickList();
    }

    /// <summary>Sets the instruction text of the pick list (call before StartPickList).</summary>
    public void SetPickListDescription(string description) { pickDescription = description; }

    /// <summary>Called by an item's interactable (OnInteracted) with its index in the pick list.</summary>
    public void PickListItemPicked(int index)
    {
        if (index < 0 || index >= pickList.Count || pickList[index].done) return;
        var it = pickList[index];
        it.done = true;
        if (it.wornObject != null) it.wornObject.SetActive(true);
        if (it.pickObjects != null) foreach (var o in it.pickObjects) DisableInteractable(o);   // the copies left on the shelf now count as wrong picks
        foreach (var other in pickList) if (!other.done) { RefreshPickList(); return; }
        pickListActive = false;
        RefreshPickList();
        handler.TaskCompleted();
    }

    private void RefreshPickList()
    {
        int total = pickList.Count, done = 0;
        foreach (var it in pickList) if (it.done) done++;
        string t = AluminiumPlant.Content.Loc.T(pickTitle ?? "");
        string d = AluminiumPlant.Content.Loc.T(pickDescription ?? "");
        titleString = t; desString = d;
        if (TitleText != null) TitleText.text = t;
        if (DescriptionText != null) DescriptionText.text = d;
        if (ProgressText != null) ProgressText.text = AluminiumPlant.Content.Loc.TF(pickListProgressFormat, done, total);
        // the Practice hint shows the same instruction + the live checklist, and speaks the next item that is still to be picked
        AluminiumPlant.Practice.PracticeSession.OnStepTitle(t);
        AluminiumPlant.Practice.PracticeSession.OnStepDescription(d);
        foreach (var it in pickList)
        {
            if (it.done || it.voice == null) continue;
            AluminiumPlant.Practice.PracticeSession.HoldVoice(AluminiumPlant.Content.Voice.Resolve(it.voice));
            break;
        }
    }

    /// <summary>Wrong pick: shows the warning in the description for a few seconds, then the instruction again (called by an interactable's OnWrongInteracted).</summary>
    public void ShowWrongSelectionWarning(string itemName)
    {
        if (!string.IsNullOrEmpty(global::PotRedressing.SequencerInteractable.WrongPickName)) itemName = global::PotRedressing.SequencerInteractable.WrongPickName;   // a wrong object: its GameObject name
        if (pickWarning != null) StopCoroutine(pickWarning);
        pickWarning = StartCoroutine(WrongWarningRoutine(itemName));
    }

    private IEnumerator WrongWarningRoutine(string itemName)
    {
        string target = AluminiumPlant.Content.Loc.T("the correct equipment");
        foreach (var it in pickList) if (!it.done) { target = AluminiumPlant.Content.Loc.T(it.itemName); break; }
        if (DescriptionText != null)
            DescriptionText.text = AluminiumPlant.Content.Loc.TF("<color=#FF4444>⚠️ <b>Incorrect Selection: {0}!</b></color>\n<color=#FFFFFF>Please locate and select the <b>{1}</b> on the shelf.</color>", AluminiumPlant.Content.Loc.T(itemName), target);
        yield return new WaitForSeconds(3.0f);
        if (DescriptionText != null && pickListActive) DescriptionText.text = AluminiumPlant.Content.Loc.T(pickDescription ?? "");
        pickWarning = null;
    }

    /// <summary>Fixed-order variant of the wrong-pick warning: names the current step (its title) and shows the step text again afterwards.</summary>
    public void ShowStepWrongWarning(string itemName)
    {
        if (!string.IsNullOrEmpty(global::PotRedressing.SequencerInteractable.WrongPickName)) itemName = global::PotRedressing.SequencerInteractable.WrongPickName;   // a wrong object: its GameObject name
        if (pickWarning != null) StopCoroutine(pickWarning);
        pickWarning = StartCoroutine(StepWrongWarningRoutine(itemName));
    }

    private IEnumerator StepWrongWarningRoutine(string itemName)
    {
        string target = !string.IsNullOrEmpty(titleString) ? titleString : AluminiumPlant.Content.Loc.T("the correct equipment");
        if (DescriptionText != null)
            DescriptionText.text = AluminiumPlant.Content.Loc.TF("<color=#FF4444>⚠️ <b>Incorrect Selection: {0}!</b></color>\n<color=#FFFFFF>Please locate and select the <b>{1}</b> on the shelf.</color>", AluminiumPlant.Content.Loc.T(itemName), target);
        yield return new WaitForSeconds(3.0f);
        if (DescriptionText != null && !string.IsNullOrEmpty(desString)) DescriptionText.text = AluminiumPlant.Practice.PracticeSession.MaskDescription(desString);
        pickWarning = null;
    }

    /// <summary>Completion: fills the checklist with one "worn" row per pick-list item, in the chosen language.</summary>
    public void PopulatePickChecklist()
    {
        if (pickChecklistContainer == null || pickChecklistRowPrefab == null) return;
        for (int i = pickChecklistContainer.childCount - 1; i >= 0; i--) Destroy(pickChecklistContainer.GetChild(i).gameObject);
        foreach (var it in pickList)
        {
            var row = Instantiate(pickChecklistRowPrefab, pickChecklistContainer);
            row.SetActive(true);
            var label = row.GetComponentInChildren<TMP_Text>();
            if (label != null)
            {
                string n = AluminiumPlant.Content.Loc.T(string.IsNullOrEmpty(it.completionName) ? it.itemName : it.completionName);
                label.text = "<color=#58B947><b>[√]</b></color>  <color=#FFFFFF>" + n + "</color>  <color=#58B947><size=80%><b>[WEARED]</b></size></color>";
            }
        }
    }

    /// <summary>Completion screen: switches off the working panels (step / description HUD, tools panel, quiz) so only the completed panel / checklist is shown.</summary>
    static readonly string[] WorkingPanels = { "Screen2_ConstantHUD", "Screen3_Tools", "Screen3_PPETrainingHUD", "Screen2_PotRedressing" };
    public static bool SceneHasCompletionPanel()
    {
        foreach (var c in UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (c.isRootCanvas && c.transform.Find("CompletionPanel") != null) return true;
        return false;
    }

    /// <summary>Training: the completed message (the text the Completion sequence writes into the step panel) is shown as a card at once, the working panels are off.</summary>
    public void ShowTrainingCompletedPanel() { StartCoroutine(TrainingCompletedRoutine()); }

    IEnumerator TrainingCompletedRoutine()
    {
        string t0 = TitleText != null ? TitleText.text : "", d0 = DescriptionText != null ? DescriptionText.text : "";
        float t = 0f;
        while (t < 4f && (TitleText == null || DescriptionText == null || (TitleText.text == t0 && DescriptionText.text == d0))) { t += Time.unscaledDeltaTime; yield return null; }
        if (AluminiumPlant.Content.TrainingComplete.IsShown) yield break;
        HideWorkingPanels();
        AluminiumPlant.Content.TrainingComplete.ShowInfo(TitleText != null ? TitleText.text : "", DescriptionText != null ? DescriptionText.text : "");
    }

    public static void HideWorkingPanels()
    {
        foreach (var c in UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (!c.isRootCanvas) continue;
            foreach (var n in WorkingPanels)
            {
                var t = c.transform.Find(n);
                if (t != null && t.gameObject.activeSelf) t.gameObject.SetActive(false);
            }
        }
    }

    /// <summary>Shows a title and a message in the step panel as they are (no Practice masking), e.g. at completion.</summary>
    public void SetCompletionTitle(string title) { if (TitleText != null) TitleText.text = AluminiumPlant.Content.Loc.T(title); }
    public void SetCompletionMessage(string message) { if (DescriptionText != null) DescriptionText.text = AluminiumPlant.Content.Loc.T(message); }
    #endregion

    #region Language textures (e.g. cabinet signboards)
    [Header("Language Textures (e.g. signboards)")]
    [SerializeField] Renderer[] languageTextureRenderers;
    [Tooltip("Name of the material whose texture changes with the language")]
    [SerializeField] string languageTextureMaterialName = "";
    [Tooltip("0 = English, 1 = Hindi, 2 = Odia")]
    [SerializeField] Texture[] languageTextures;

    /// <summary>Sets the texture of the language material on the listed renderers: 0 = English, 1 = Hindi, 2 = Odia (called by the language buttons).</summary>
    public void SetLanguageTexture(int index)
    {
        if (languageTextures == null || index < 0 || index >= languageTextures.Length || languageTextures[index] == null) return;
        Texture tex = languageTextures[index];
        if (languageTextureRenderers == null) return;
        foreach (var r in languageTextureRenderers)
        {
            if (r == null) continue;
            Material[] mats = r.materials;   // per-renderer instances, so the material asset itself is never changed
            foreach (var m in mats)
            {
                if (m == null || !m.name.StartsWith(languageTextureMaterialName)) continue;
                if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", tex);
                if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex", tex);
            }
        }
    }
    #endregion

    #region Practice recording (login, report)
    /// <summary>First task of a Practice module: asks for User ID + PIN (admin.json); the task completes when the login succeeds. Skipped if someone is already logged in.</summary>
    public void StartPracticeLogin()
    {
        if (AluminiumPlant.Practice.PracticeRecorder.User != null) { handler.TaskCompleted(); return; }
        AluminiumPlant.Practice.PracticeLoginPanel.Show(() => handler.TaskCompleted());
    }

    /// <summary>End of the module: stops the timer, saves the record to practice.json and shows the report to the user.</summary>
    public void FinishPractice()
    {
        var rec = AluminiumPlant.Practice.PracticeRecorder.Finish();
        if (rec != null) AluminiumPlant.Practice.PracticeReportPanel.Show(rec, AluminiumPlant.Practice.PracticeRecorder.LastSaveError, null);
    }

    /// <summary>For a module that can be followed by another scene (PPE -> Pot Redressing): the session is only closed (and the report shown) when that next scene is not available.</summary>
    public void FinishPracticeUnlessContinues(string nextScene)
    {
        if (!string.IsNullOrEmpty(nextScene) && Application.CanStreamedLevelBeLoaded(nextScene)) return;
        FinishPractice();
    }
    #endregion

    #region Wait helpers (PPE Practice)
    /// <summary>Completes the task once the given panel is hidden (the language panel hides itself when the language and its voices are ready).</summary>
    public void TaskCompleteWhenHidden(GameObject panel) => StartCoroutine(WaitHiddenThenComplete(panel));
    private IEnumerator WaitHiddenThenComplete(GameObject panel)
    {
        yield return null;
        while (panel != null && panel.activeInHierarchy) yield return null;
        handler.TaskCompleted();
    }

    /// <summary>End of a Practice module: when the narration has finished, shows the "Practice completed" card (back to Mode Select / exit).</summary>
    public void ShowPracticeEndAfterVoice() => StartCoroutine(PracticeEndAfterVoice());
    private IEnumerator PracticeEndAfterVoice()
    {
        yield return new WaitForSeconds(0.6f);
        while (IsNarrating) yield return null;
        AluminiumPlant.Content.TrainingComplete.ShowPracticeEnd();
    }
    #endregion

    #region Fade Logic
    public void FadeIn() => StartCoroutine(FadeTo(1f));
    public void FadeOut() => StartCoroutine(FadeTo(0f));
    public void TaskComplete_WithFade() => StartCoroutine(FadeTo(1f, () => handler.TaskCompleted()));
    public void NextSequence_WithFade() => StartCoroutine(FadeTo(1f, () => handler.NextSequence()));
    public void PreviousSequence_WithFade() => StartCoroutine(FadeTo(1f, () => handler.PreviousSequence()));
    public void ReloadSequence_WithFade() => StartCoroutine(FadeTo(1f, () => handler.ReloadSequence()));
    public void SelectSequence_WithFade(int n) => StartCoroutine(FadeTo(1f, () => handler.SequenceSelect(n)));

    private IEnumerator FadeTo(float targetAlpha, Action action = null)
    {
        Color color = fadeMaterial.color;
        float startAlpha = color.a; float time = 0f;
        while (time < fadeDuration)
        {
            float alpha = Mathf.Lerp(startAlpha, targetAlpha, time / fadeDuration);
            fadeMaterial.color = new Color(color.r, color.g, color.b, alpha);
            time += Time.deltaTime; yield return null;
        }
        fadeMaterial.color = new Color(color.r, color.g, color.b, targetAlpha);
        action?.Invoke();
    }
    #endregion

    #region Helper & Android
    public void ExitApp() { PlayerPrefs.SetInt("Module", 0); Application.Quit(); }
    public void LoadScene(string a) => SceneManager.LoadScene(a);
    public void WaittoTaskComplete(float time) => StartCoroutine(TaskCompletetime(time));
    IEnumerator TaskCompletetime(float time) { yield return new WaitForSeconds(time); handler.TaskCompleted(); }
    #endregion

    #region Obj Highlight
    public void TransParentEffect(GameObject targetObject)
    {
        Renderer[] renderers = targetObject.GetComponentsInChildren<Renderer>(true);

        if (renderers.Length > 0)
        {
            if (transparencyCoroutine != null)
                StopCoroutine(transparencyCoroutine);

            transparencyCoroutine = StartCoroutine(DelayedTransparentEffect(renderers, 0.1f));
        }
    }

    private IEnumerator DelayedTransparentEffect(Renderer[] renderers, float delay)
    {
        yield return new WaitForSeconds(delay);

        _isTransparent = true;

        yield return StartCoroutine(ApplyEffect(renderers));
    }

    public void StopTransparentEffect()
    {
        _isTransparent = false;
    }

    private IEnumerator ApplyEffect(Renderer[] renderers)
    {
        // Store original materials for each renderer
        Material[][] originalMaterials = new Material[renderers.Length][];

        for (int i = 0; i < renderers.Length; i++)
        {
            originalMaterials[i] = renderers[i].materials;

            Material[] ghostMaterials = new Material[originalMaterials[i].Length];

            for (int j = 0; j < ghostMaterials.Length; j++)
            {
                ghostMaterials[j] = transparentMaterial;
            }

            renderers[i].materials = ghostMaterials;
        }

        while (_isTransparent)
            yield return null;

        // Restore original materials
        for (int i = 0; i < renderers.Length; i++)
        {
            if (renderers[i] != null)
                renderers[i].materials = originalMaterials[i];
        }

        transparencyCoroutine = null;
    }
    #endregion

    #region Canvas Setup
    public void PlayerPosChange(Transform t)
    {
        if (player == null || t == null) return;
        CharacterController cc = player.GetComponent<CharacterController>();
        if (cc != null && cc.enabled)
        {
            cc.enabled = false;
            player.transform.SetPositionAndRotation(t.position, t.rotation);
            Physics.SyncTransforms();
            cc.enabled = true;
        }
        else
        {
            player.transform.SetPositionAndRotation(t.position, t.rotation);
            Physics.SyncTransforms();
        }
        ApplyViewFov(t);
    }

    private float defaultFov = -1f;

    private Camera PlayerCamera()
    {
        if (player == null) return null;
        var cam = player.GetComponent<Camera>();
        return cam != null ? cam : player.GetComponentInChildren<Camera>();
    }

    private float DefaultFov()
    {
        if (defaultFov < 0f)
        {
            var cam = PlayerCamera();
            defaultFov = cam != null ? cam.fieldOfView : 60f;
        }
        return defaultFov;
    }

    // A position can carry a CameraViewPreset with its own field of view; otherwise the normal one is used.
    private void ApplyViewFov(Transform t)
    {
        var cam = PlayerCamera();
        if (cam == null) return;
        var pre = t != null ? t.GetComponent<CameraViewPreset>() : null;
        cam.fieldOfView = (pre != null && pre.fieldOfView > 0f) ? pre.fieldOfView : DefaultFov();
    }

    /// <summary>Turns the camera to the direction (and zoom) of the given view without moving it.
    /// Used to frame each step's tool animation from the fixed camera position.</summary>
    public void LookChange(Transform t)
    {
        if (t == null || player == null) return;
        var wc = player.GetComponent<WalkthroughController>();
        if (wc == null) wc = WalkthroughController.Active;
        var pre = t.GetComponent<CameraViewPreset>();
        float fov = (pre != null && pre.fieldOfView > 0f) ? pre.fieldOfView : DefaultFov();
        float dur = pre != null ? pre.duration : 0.8f;
        if (wc != null) wc.SmoothLookTo(t.rotation, dur, fov);
        else player.transform.rotation = t.rotation;
    }
    public void UIPosChange(Transform t) { _nextCanvasTransform = t; UI_Canvas.transform.localPosition = _nextCanvasTransform.localPosition; UI_Canvas.transform.localRotation = _nextCanvasTransform.localRotation; }
    // Practice mode: the training text is kept as the hint and the on-screen text is masked.
    public void SetTitle(string title)
    {
        titleString = AluminiumPlant.Content.Loc.T(title);
        AluminiumPlant.Practice.PracticeSession.OnStepTitle(titleString);
        if (TitleText != null) TitleText.text = AluminiumPlant.Practice.PracticeSession.MaskTitle(titleString);
    }
    public void SetDescription(string des)
    {
        desString = AluminiumPlant.Content.Loc.T(des);
        AluminiumPlant.Practice.PracticeSession.OnStepDescription(desString);
        if (DescriptionText != null) DescriptionText.text = AluminiumPlant.Practice.PracticeSession.MaskDescription(desString);
    }
    public void SetProgress(string prog) { if (ProgressText != null) ProgressText.text = AluminiumPlant.Content.Loc.T(prog); }
    public void ShowCompletionScreen()
    {
        if (AluminiumPlant.PotRedressing.PotRedressingUIManager.Instance != null)
        {
            AluminiumPlant.PotRedressing.PotRedressingUIManager.Instance.DisplayCompletion();
        }
    }
    #endregion

    private void OnDisable()
    {
        if (handler != null) handler.StopAllCoroutines();
        this.StopAllCoroutines();
    }

    #region Pot Redressing Helpers
    /// <summary>True while a narration clip is still being spoken. The sequence waits for this before it
    /// moves on to the next task / step, so the voice-over is never cut off.</summary>
    public AudioSource NarrationSource { get { return Voice_Audio; } }

    public bool IsNarrating
    {
        get { return Voice_Audio != null && Voice_Audio.isActiveAndEnabled && Voice_Audio.isPlaying; }
    }

    public void PlayVoiceOver(AudioClip clip)
    {
        clip = AluminiumPlant.Content.Voice.Resolve(clip);   // generated-voice swap (JSON driven)
        if (AluminiumPlant.Practice.PracticeSession.HoldVoice(clip)) return;   // Practice: narration only on hint
        if (clip != null && Voice_Audio != null)
        {
            Voice_Audio.Stop();
            Voice_Audio.clip = clip;
            Voice_Audio.Play();
        }
    }

    /// <summary>Always spoken, also in Practice: quiz questions / results and wrong-pick feedback (not step narration).</summary>
    public void PlayVoiceOverAlways(AudioClip clip)
    {
        clip = AluminiumPlant.Content.Voice.Resolve(clip);
        if (clip != null && Voice_Audio != null)
        {
            Voice_Audio.Stop();
            Voice_Audio.clip = clip;
            Voice_Audio.Play();
        }
    }

    private AudioClip wrongFeedbackClip;

    /// <summary>Wrong-pick voice. It is cut off as soon as the learner picks something else.</summary>
    public void PlayWrongFeedback(AudioClip clip)
    {
        wrongFeedbackClip = AluminiumPlant.Content.Voice.Resolve(clip);
        PlayVoiceOverAlways(clip);
    }

    public void StopWrongFeedback()
    {
        if (wrongFeedbackClip != null && Voice_Audio != null && Voice_Audio.clip == wrongFeedbackClip && Voice_Audio.isPlaying) Voice_Audio.Stop();
        wrongFeedbackClip = null;
    }

    public void PlaySFX(AudioClip clip)
    {
        if (clip != null && BG_Audio != null)
        {
            BG_Audio.PlayOneShot(clip);
        }
    }


    public void HighlightObject(GameObject target)
    {
        if (target != null)
        {
            TransParentEffect(target);
        }
    }

    public void UnhighlightObject(GameObject target)
    {
        StopTransparentEffect();
    }

    public void MoveCameraTarget(Transform target)
    {
        if (target == null) return;
        WalkthroughController wc = FindFirstObjectByType<WalkthroughController>();
        if (wc != null) wc.CameraPosChange(target);
        else PlayerPosChange(target);
    }

    public void EnableAnimator(GameObject target)
    {
        if (target == null) return;
        Animator a = target.GetComponent<Animator>();
        if (a != null) a.enabled = true;
    }

    public void EnableInteractable(GameObject target)
    {
        if (target == null) return;
        if (AluminiumPlant.PotRedressing.FreeToolSelection.IsPicked(target)) return;   // Practice tool list: a picked tool stays picked
        var interactable = target.GetComponent<PotRedressing.SequencerInteractable>();
        if (interactable != null)
        {
            interactable.SetActiveInteractable(true);
        }
    }

    /// <summary>For an object that carries both an "open" and a "close" interactable (the hoods): enables the close one.</summary>
    public void EnableCloseInteractable(GameObject target)
    {
        if (target == null) return;
        foreach (var si in target.GetComponents<PotRedressing.SequencerInteractable>())
            if (!string.IsNullOrEmpty(si.interactionId) && si.interactionId.EndsWith("_close")) { si.SetActiveInteractable(true); return; }
    }

    public void DisableInteractable(GameObject target)
    {
        if (target == null) return;
        var interactable = target.GetComponent<PotRedressing.SequencerInteractable>();
        if (interactable != null)
        {
            interactable.SetActiveInteractable(false);
        }
    }

    public void ShowPOI(GameObject target)
    {
        if (target == null) return;
        if (AluminiumPlant.Practice.PracticeSession.ActiveHere) return;   // Practice: arrow only after a wrong pick (see SequencerInteractable.RevealCorrect)
        var marker = target.GetComponent<PotRedressing.PointOfInterestMarker>();
        if (marker != null)
        {
            marker.enabled = true;
            marker.SetVisible(true);
        }
    }

    public void EnableCardSelectionMode()
    {
        if (AluminiumPlant.PotRedressing.PotRedressingUIManager.Instance != null)
        {
            AluminiumPlant.PotRedressing.PotRedressingUIManager.Instance.EnableCardSelectionMode();
        }
    }

    /*public void EnableScraperButtonInCardsContainer()
    {
        GameObject scraper = GameObject.Find("Mach-AluminiumScraper");
        if (scraper != null)
        {
            Animator anim = scraper.GetComponent<Animator>();
            if (anim != null) anim.enabled = false;
        }

        GameObject cardsContainer = GameObject.Find("CardsContainer");
        GameObject buttonGO = null;
        if (cardsContainer != null)
        {
            Transform t = cardsContainer.transform.Find("Aluminium Scraper") ?? cardsContainer.transform.Find("Card_Scraper");
            if (t != null) buttonGO = t.gameObject;
        }
        if (buttonGO == null)
        {
            buttonGO = GameObject.Find("Aluminium Scraper");
        }

        if (buttonGO != null)
        {
            buttonGO.SetActive(true);
            Button btn = buttonGO.GetComponent<Button>();
            if (btn != null)
            {
                btn.enabled = true;
                btn.onClick.RemoveListener(OnClick_AluminiumScraperButton);
                btn.onClick.AddListener(OnClick_AluminiumScraperButton);
            }
        }
    }*/

    /*public void EnableHammerButtonInCardsContainer()
    {
        GameObject hammer = GameObject.Find("Mach-Hammer");
        if (hammer != null)
        {
            Animator anim = hammer.GetComponent<Animator>();
            if (anim != null) anim.enabled = false;
        }

        GameObject cardsContainer = GameObject.Find("CardsContainer");
        GameObject buttonGO = null;
        if (cardsContainer != null)
        {
            Transform t = cardsContainer.transform.Find("Crust Breaking Hammer") ?? cardsContainer.transform.Find("Card_Hammer") ?? cardsContainer.transform.Find("Hammer");
            if (t != null) buttonGO = t.gameObject;
        }
        if (buttonGO == null)
        {
            buttonGO = GameObject.Find("Crust Breaking Hammer");
        }

        if (buttonGO != null)
        {
            buttonGO.SetActive(true);
            Button btn = buttonGO.GetComponent<Button>();
            if (btn != null)
            {
                btn.enabled = true;
                *//*btn.onClick.RemoveListener(OnClick_CrustBreakingHammerButton);
                btn.onClick.AddListener(OnClick_CrustBreakingHammerButton);*//*
            }
        }
    }*/

    /*public void OnClick_AluminiumScraperButton()
    {
        if (AluminiumPlant.PotRedressing.AluminiumScraperDustController.Instance != null)
        {
            AluminiumPlant.PotRedressing.AluminiumScraperDustController.Instance.OnClick_StartScraperAnimation();
        }
        else
        {
            GameObject scraper = GameObject.Find("Mach-AluminiumScraper");
            if (scraper != null)
            {
                var ctrl = scraper.GetComponent<AluminiumPlant.PotRedressing.AluminiumScraperDustController>();
                if (ctrl != null) ctrl.OnClick_StartScraperAnimation();
                else
                {
                    scraper.SetActive(true);
                    Animator anim = scraper.GetComponent<Animator>();
                    if (anim != null)
                    {
                        anim.enabled = true;
                        anim.Play("PickScraper-Animation", 0, 0f);
                    }
                }
            }
        }
    }*/

    /*public void OnClick_CrustBreakingHammerButton()
    {
        if (AluminiumPlant.PotRedressing.AluminiumHammerAnimationController.Instance != null)
        {
            AluminiumPlant.PotRedressing.AluminiumHammerAnimationController.Instance.OnClick_StartHammerAnimation();
        }
        else
        {
            GameObject hammer = GameObject.Find("Mach-Hammer");
            if (hammer != null)
            {
                var ctrl = hammer.GetComponent<AluminiumPlant.PotRedressing.AluminiumHammerAnimationController>();
                if (ctrl == null) ctrl = hammer.AddComponent<AluminiumPlant.PotRedressing.AluminiumHammerAnimationController>();
                ctrl.OnClick_StartHammerAnimation();
            }
        }
    }*/

    public void CompleteTaskWithDelay(float seconds)
    {
        StartCoroutine(CompleteTaskDelayedRoutine(seconds));
    }

    private IEnumerator CompleteTaskDelayedRoutine(float seconds)
    {
        if (seconds > 0f)
            yield return new WaitForSeconds(seconds);
        if (handler != null) handler.TaskCompleted();
        else if (SequenceHandler.instance != null) SequenceHandler.instance.TaskCompleted();
    }

    // 27-Step Process Helper Wrappers
    public void Step_01_WorkplaceIntro() => AluminiumPlant.PotRedressing.PotRedressingProcessManager.Instance?.StartWorkplaceIntroduction();
    public void Step_02_ToolSelection() => AluminiumPlant.PotRedressing.PotRedressingProcessManager.Instance?.SetupToolSelectionStep();
    public void Step_03_AssignedPot() => AluminiumPlant.PotRedressing.PotRedressingProcessManager.Instance?.SetupAssignedPotStep();
    public void Step_04_HazardVerification() => AluminiumPlant.PotRedressing.PotRedressingProcessManager.Instance?.SetupHazardVerificationStep();
    public void Step_05_VerifyPotNumber() => AluminiumPlant.PotRedressing.PotRedressingProcessManager.Instance?.SetupVerifyPotNumberStep();
    public void Step_06_OpenHoods() => AluminiumPlant.PotRedressing.PotRedressingProcessManager.Instance?.SetupOpenHoodsStep();
    public void Step_07_BeamTopCleaning() => AluminiumPlant.PotRedressing.PotRedressingProcessManager.Instance?.StartPerformTask("BeamTop", "Beam Top Cleaning", "Clean deposited bath material and dust from the beam top using the Aluminium Scraper.", "Hold LMB & drag scraper across beam top (0-100%)", AluminiumPlant.PotRedressing.PotRedressingProcessManager.Instance.beamTopArea);
    public void Step_08_RiserTopCleaning() => AluminiumPlant.PotRedressing.PotRedressingProcessManager.Instance?.StartPerformTask("RiserTop", "Riser Top Cleaning", "Clean deposited alumina and crust from the riser top using the scraper.", "Hold LMB & drag scraper across riser top (0-100%)", AluminiumPlant.PotRedressing.PotRedressingProcessManager.Instance.riserTopArea);
    public void Step_09_WebPlateCleaning() => AluminiumPlant.PotRedressing.PotRedressingProcessManager.Instance?.StartPerformTask("WebPlate", "Web Plate Cleaning", "Clean the web plate and ensure removed material is kept inside the pot.", "Hold LMB & scrape web plate area (0-100%)", AluminiumPlant.PotRedressing.PotRedressingProcessManager.Instance.webPlateArea);
    public void Step_10_PotTopInspection() => AluminiumPlant.PotRedressing.PotRedressingProcessManager.Instance?.SetupPotTopInspectionStep();
    public void Step_11_HardCrustBreaking() => AluminiumPlant.PotRedressing.PotRedressingProcessManager.Instance?.SetupHardCrustBreakingStep();
    public void Step_12_BoulderRemoval() => AluminiumPlant.PotRedressing.PotRedressingProcessManager.Instance?.SetupBoulderRemovalStep();
    public void Step_14_AnodeCoverLevelling() => AluminiumPlant.PotRedressing.PotRedressingProcessManager.Instance?.StartPerformTask("Levelling", "Anode Cover Levelling", "Redistribute cover material to create an even profile and maintain 6-7 cm cover height.", "Hold LMB & level cover to 6.0 - 7.0 cm target", AluminiumPlant.PotRedressing.PotRedressingProcessManager.Instance.anodeCoverArea, true);
    public void Step_15_GapMaking() => AluminiumPlant.PotRedressing.PotRedressingProcessManager.Instance?.StartPerformTask("GapMaking", "Gap Making", "Carve a clean continuous gap along the anode line using the L-Shaped Tool.", "Hold LMB & drag L-Tool along gap guide line (0-100%)", AluminiumPlant.PotRedressing.PotRedressingProcessManager.Instance.gapPathArea);
    public void Step_16_SideFlameInspection() => AluminiumPlant.PotRedressing.PotRedressingProcessManager.Instance?.SetupSideFlameInspectionStep();
    public void Step_17_SideFlameControl() => AluminiumPlant.PotRedressing.PotRedressingProcessManager.Instance?.SetupSideFlameControlStep();
    public void Step_18_RimPlateCleaning() => AluminiumPlant.PotRedressing.PotRedressingProcessManager.Instance?.StartPerformTask("RimPlate", "Rim Plate Cleaning", "Clean the rim plate surface around the pot shell with the scraper.", "Hold LMB & scrape rim plate (0-100%)", AluminiumPlant.PotRedressing.PotRedressingProcessManager.Instance.rimPlateArea);
    public void Step_19_ChannelMaking() => AluminiumPlant.PotRedressing.PotRedressingProcessManager.Instance?.StartPerformTask("ChannelMaking", "Channel Making", "Create a continuous central channel using the scraper.", "Hold LMB & carve central channel path (0-100%)", AluminiumPlant.PotRedressing.PotRedressingProcessManager.Instance.channelPathArea);
    public void Step_20_BreakerHoleCleaning() => AluminiumPlant.PotRedressing.PotRedressingProcessManager.Instance?.StartPerformTask("BreakerHole", "Breaker Hole Cleaning", "Remove crust blockage and accumulated material from the breaker hole.", "Hold LMB & clear breaker hole blockage (0-100%)", AluminiumPlant.PotRedressing.PotRedressingProcessManager.Instance.breakerHoleArea);
    public void Step_21_FeederHoleInspection() => AluminiumPlant.PotRedressing.PotRedressingProcessManager.Instance?.SetupFeederHoleStep();
    public void Step_22_SideWallHandling() => AluminiumPlant.PotRedressing.PotRedressingProcessManager.Instance?.StartPerformTask("SideWall", "Side Wall Material Handling", "Break side-wall solids and redistribute toward the centre channel to restore the cover profile.", "Hold LMB & redistribute side material (0-100%)", AluminiumPlant.PotRedressing.PotRedressingProcessManager.Instance.sideWallArea);
    public void Step_23_Housekeeping() => AluminiumPlant.PotRedressing.PotRedressingProcessManager.Instance?.SetupHousekeepingStep();
    public void Step_24_ObservationReporting() => AluminiumPlant.PotRedressing.PotRedressingProcessManager.Instance?.SetupFaultReportingStep();
    public void Step_25_CloseHoods() => AluminiumPlant.PotRedressing.PotRedressingProcessManager.Instance?.SetupCloseHoodsStep();
    public void Step_26_FinalInspection() => AluminiumPlant.PotRedressing.PotRedressingProcessManager.Instance?.SetupFinalInspectionStep();
    public void Step_27_TrainingCompletion() => AluminiumPlant.PotRedressing.PotRedressingProcessManager.Instance?.SetupTrainingCompletionStep();
    #endregion
}
