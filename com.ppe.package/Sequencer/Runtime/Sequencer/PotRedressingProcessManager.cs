using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using PotRedressing;

namespace AluminiumPlant.PotRedressing
{
    public enum InteractionType
    {
        Select,     // Look -> Highlight -> Click -> Validate
        Operate,    // Approach -> Click -> Action/Anim -> Validate
        Perform,    // Tool select -> Mouse Drag/Click -> 0-100% Progress -> Validate
        Inspect     // Observe -> Select/Check -> Compare condition
    }

    [System.Serializable]
    public class FaultReportQuestion
    {
        public string defectTitle;
        public string defectDescription;
        public string[] options;
        public int correctOptionIndex;
        public string feedbackCorrect;
        public string feedbackIncorrect;
    }

    [System.Serializable]
    public class FinalInspectionCriterion
    {
        public string criterionName;
        public string expectedCondition;
        [HideInInspector] public bool isVerified;
    }

    public class PotRedressingProcessManager : MonoBehaviour
    {
        private static PotRedressingProcessManager instance;
        public static PotRedressingProcessManager Instance
        {
            get
            {
                if (instance == null) instance = Object.FindFirstObjectByType<PotRedressingProcessManager>();
                return instance;
            }
            private set { instance = value; }
        }

        [Header("Sequencer & UI")]
        public SequenceHandler sequenceHandler;
        public PotRedressingUIManager uiManager;
        public WalkthroughController playerController;

        [Header("Audio SFX")]
        public AudioClip sfxClick;
        public AudioClip sfxScrape;
        public AudioClip sfxHammer;
        public AudioClip sfxPour;
        public AudioClip sfxExtinguish;
        public AudioClip sfxDoor;
        public AudioClip sfxSuccess;
        public AudioClip sfxWarning;

        [Header("Tool Selection (Step 02)")]
        public List<GameObject> validToolObjects = new List<GameObject>();
        public List<GameObject> wrongToolObjects = new List<GameObject>();
        public List<string> collectedToolIds = new List<string>();

        [Header("Pot Identification (Steps 03 & 05)")]
        public string targetPotNumber = "3308";
        public GameObject assignedPotPlate;
        public List<GameObject> otherPotPlates = new List<GameObject>();

        [Header("Hazard Verification (Step 04)")]
        public List<GameObject> hazardCheckPoints = new List<GameObject>();
        private HashSet<GameObject> verifiedHazards = new HashSet<GameObject>();

        [Header("Hoods (Steps 06 & 25)")]
        public GameObject door3_Closed;
        public GameObject door2_Closed;
        public GameObject door3_Open;
        public GameObject door2_Open;
        public int openHoodCount = 0;
        public const int MaxPermittedOpenHoods = 2;

        [Header("Cleaning & Performing Areas (Steps 07, 08, 09, 14, 15, 18, 19, 20, 22)")]
        public GameObject beamTopArea;
        public GameObject riserTopArea;
        public GameObject webPlateArea;
        public GameObject rimPlateArea;
        public GameObject channelPathArea;
        public GameObject breakerHoleArea;
        public GameObject feederHoleArea;
        public GameObject sideWallArea;
        public GameObject anodeCoverArea;
        public GameObject gapPathArea;

        [Header("Crust & Boulders (Steps 10, 11, 12, 13)")]
        public GameObject hardCrustObject;
        public List<GameObject> bathBoulders = new List<GameObject>();
        public GameObject collectionTrolley;
        public GameObject carriedBoulderVisual;
        public int requiredBoulderCount = 4;
        private int bouldersInTrolley = 0;
        private bool isCarryingBoulder = false;
        private int crustStrikes = 0;
        private const int RequiredCrustStrikes = 5;

        [Header("Side Flame (Steps 16, 17)")]
        public GameObject sideFlameObject;
        public GameObject shovelSandObject;
        private int sandPours = 0;
        private const int RequiredSandPours = 5;

        [Header("Housekeeping (Step 23)")]
        public List<GameObject> housekeepingDebris = new List<GameObject>();
        private int debrisClearedCount = 0;

        [Header("Observation / Fault Reporting (Step 24)")]
        public List<FaultReportQuestion> faultQuestions = new List<FaultReportQuestion>();
        public int currentFaultQuestionIndex = 0;

        [Header("Final Inspection (Step 26)")]
        public List<FinalInspectionCriterion> finalInspectionCriteria = new List<FinalInspectionCriterion>();

        // Active Perform task state
        private bool isPerformingTask = false;
        private float currentTaskProgress = 0f;
        private string activePerformTaskName = "";
        private float coverCurrentHeight = 9.5f; // Initial unlevelled height in cm
        private const float TargetCoverHeightMin = 6.0f;
        private const float TargetCoverHeightMax = 7.0f;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;

            InitializeDefaultQuestions();
            InitializeFinalInspectionCriteria();
        }

        private void Start()
        {
            if (sequenceHandler == null) sequenceHandler = FindFirstObjectByType<SequenceHandler>();
            if (uiManager == null) uiManager = FindFirstObjectByType<PotRedressingUIManager>();
            if (playerController == null) playerController = FindFirstObjectByType<WalkthroughController>();
        }

        private void Update()
        {
            if (isPerformingTask)
            {
                HandlePerformTaskInput();
            }
        }

        public void InitializeDefaultQuestions()
        {
            if (faultQuestions.Count > 0) return;

            faultQuestions.Add(new FaultReportQuestion
            {
                defectTitle = "Observation 1: Damaged Pot Hood",
                defectDescription = "During pot top inspection, you observe a severely warped and cracked pot hood on the adjacent section.",
                options = new string[] {
                    "Ignore and continue normal redressing",
                    "Replace the damaged hood immediately before starting operation",
                    "Use scrap wire to bind the cracked hood",
                    "Leave hood completely open during operation"
                },
                correctOptionIndex = 1,
                feedbackCorrect = "Correct! Damaged hoods must be replaced to ensure safe fume extraction and temperature integrity.",
                feedbackIncorrect = "Incorrect. Damaged hoods must be replaced immediately to maintain fume capture standards."
            });

            faultQuestions.Add(new FaultReportQuestion
            {
                defectTitle = "Observation 2: Misaligned Pot Hood Enclosure",
                defectDescription = "A pot hood is closed but misaligned with a 5 cm air gap at the top rim.",
                options = new string[] {
                    "Re-align and seat the hood flush to ensure zero gap",
                    "Leave it as it allows fresh air into the pot",
                    "Cover the gap with loose alumina powder",
                    "Kick the hood into position while standing on the rim"
                },
                correctOptionIndex = 0,
                feedbackCorrect = "Correct! Proper alignment and flush sealing are mandatory to prevent toxic gas escape.",
                feedbackIncorrect = "Incorrect. The hood must be safely re-aligned flush with no gaps."
            });

            faultQuestions.Add(new FaultReportQuestion
            {
                defectTitle = "Observation 3: Bent Web Plate",
                defectDescription = "The web plate structure shows visible deformation and bending near the beam connection.",
                options = new string[] {
                    "Strike it with a heavy hammer to straighten it",
                    "Inform Technical In-Charge and log the defect for maintenance",
                    "Cover the bend with alumina and ignore",
                    "Cut off the bent portion"
                },
                correctOptionIndex = 1,
                feedbackCorrect = "Correct! Structural defects must be immediately reported to the Technical In-Charge.",
                feedbackIncorrect = "Incorrect. Structural deformations must be logged and reported to Technical In-Charge."
            });

            faultQuestions.Add(new FaultReportQuestion
            {
                defectTitle = "Observation 4: Shop Floor to Catwalk Gap",
                defectDescription = "You observe a gap hazard between the shop floor plate and the catwalk edge.",
                options = new string[] {
                    "Step over it without informing anyone",
                    "Immediately inform Shift In-Charge and place safety barricade",
                    "Place a loose wooden plank across the gap",
                    "Throw waste material into the gap"
                },
                correctOptionIndex = 1,
                feedbackCorrect = "Correct! Floor gaps present severe fall/trip hazards and must be reported to the Shift In-Charge.",
                feedbackIncorrect = "Incorrect. Gaps must be reported to the Shift In-Charge and secured."
            });
        }

        public void InitializeFinalInspectionCriteria()
        {
            if (finalInspectionCriteria.Count > 0) return;

            finalInspectionCriteria.Add(new FinalInspectionCriterion { criterionName = "Hood Alignment & Seal", expectedCondition = "Both hoods closed flush with 0 air gap" });
            finalInspectionCriteria.Add(new FinalInspectionCriterion { criterionName = "Anode Cover Height", expectedCondition = "Uniform cover at 6.0 - 7.0 cm target height" });
            finalInspectionCriteria.Add(new FinalInspectionCriterion { criterionName = "Gap Continuity", expectedCondition = "Continuous, clean L-gap along anode line" });
            finalInspectionCriteria.Add(new FinalInspectionCriterion { criterionName = "Central Channel Quality", expectedCondition = "Clear, unobstructed central channel formed" });
            finalInspectionCriteria.Add(new FinalInspectionCriterion { criterionName = "Side Flame Status", expectedCondition = "All flare-ups completely extinguished & covered" });
            finalInspectionCriteria.Add(new FinalInspectionCriterion { criterionName = "Hard Boulder Removal", expectedCondition = "All bath boulders placed inside collection trolley" });
            finalInspectionCriteria.Add(new FinalInspectionCriterion { criterionName = "Tool Stowage & Accounting", expectedCondition = "All 8 tools returned safely to designated racks" });
            finalInspectionCriteria.Add(new FinalInspectionCriterion { criterionName = "Workplace Housekeeping", expectedCondition = "Catwalk, floor, and pot surroundings clear of debris" });
        }

        #region Centralized Interaction Dispatcher
        public void OnInteractableTriggered(global::PotRedressing.SequencerInteractable inter)
        {
            if (inter == null) return;
            string id = inter.interactionId;
            GameObject go = inter.gameObject;

            // Fallback matching if interactionId wasn't explicitly set
            if (string.IsNullOrEmpty(id))
            {
                id = go.name.ToLower();
            }

            // 1. Tool Selection (Step 02)
            if (id.StartsWith("tool_") || id.Contains("scraper") || id.Contains("scrapper") || id.Contains("crowbar") || 
                id.Contains("shovel") || id.Contains("skimmer") || id.Contains("hammer") || id.Contains("ltool") || 
                id.Contains("l_tool") || id.Contains("l-shape") || id.Contains("tray"))
            {
                string toolKey = id.StartsWith("tool_") ? id.Substring(5).ToLower() : id;
                if (toolKey.Contains("scrapper") || toolKey.Contains("scraper")) toolKey = "scraper";
                else if (toolKey.Contains("crowbar")) toolKey = "crowbar";
                else if (toolKey.Contains("shovel")) toolKey = "shovel";
                else if (toolKey.Contains("skimmer")) toolKey = "skimmer";
                else if (toolKey.Contains("hammer")) toolKey = "hammer";
                else if (toolKey.Contains("ltool") || toolKey.Contains("l_tool") || toolKey.Contains("l-shape")) toolKey = "ltool";
                else if (toolKey.Contains("tray")) toolKey = "tray";

                bool isValid = !id.Contains("wrong") && !id.Contains("unsafe");
                OnToolSelected(toolKey, go, isValid);
                return;
            }

            // 2. Pot Identification (Steps 03 & 05)
            if (id.StartsWith("pot_") || id.Contains("potplate") || id.Contains("3308") || id.Contains("3307") || id.Contains("3309"))
            {
                string potNum = "3308";
                if (id.Contains("3307")) potNum = "3307";
                else if (id.Contains("3309")) potNum = "3309";
                else if (id.Contains("3308")) potNum = "3308";

                /*if (sequenceHandler != null && sequenceHandler.currentSequenceIndex == 4) // Step 05
                {
                    if (potNum == targetPotNumber) OnFinalPotNumberConfirmed();
                    else OnPotPlateClicked(potNum, go);
                }*/
                else
                {
                    OnPotPlateClicked(potNum, go);
                }
                return;
            }

            // 3. Hazard Checkpoints (Step 04)
            if (id.StartsWith("hazard_") || id.Contains("hazard"))
            {
                OnHazardPointVerified(go, inter.interactableName);
                return;
            }

            // 4. Hood Doors (Steps 06 & 25)
            if (id == "door_3_open" || id == "door3_open" || id == "door3_c" || id.Contains("door3_c"))
            {
                OnHoodOpened("Door3");
                return;
            }
            if (id == "door_2_open" || id == "door2_open" || id == "door2_c" || id.Contains("door2_c"))
            {
                OnHoodOpened("Door2");
                return;
            }
            if (id == "door_3_close" || id == "door3_close" || id == "door3" || id.Contains("door3"))
            {
                OnHoodClosed("Door3");
                return;
            }
            if (id == "door_2_close" || id == "door2_close" || id == "door2" || id.Contains("door2"))
            {
                OnHoodClosed("Door2");
                return;
            }

            // 5. Hard Crust Breaking (Step 11)
            if (id == "crust" || id.Contains("crust"))
            {
                OnCrustStruck();
                return;
            }

            // 6. Boulder Removal (Step 12)
            if (id.StartsWith("boulder") || id.Contains("boulder"))
            {
                OnBoulderPicked(go);
                return;
            }

            // 7. Trolley Placement (Step 13)
            if (id == "trolley" || id.Contains("trolley"))
            {
                OnTrolleyClicked();
                return;
            }

            // 8. Housekeeping (Step 23)
            if (id.StartsWith("debris") || id.Contains("debris"))
            {
                OnHousekeepingDebrisCleared(go);
                return;
            }

            // 9. Side Flame (Step 17)
            if (id == "side_flame" || id == "shovel_sand" || id.Contains("fire") || id.Contains("flame"))
            {
                OnSandPouredOnFlame();
                return;
            }
        }
        #endregion

        #region Step 01 - Workplace Introduction
        public void StartWorkplaceIntroduction()
        {
            if (uiManager != null && uiManager.potRedressingModal != null && !uiManager.potRedressingModal.activeSelf && !uiManager.controlGuidelinesModal.activeSelf)
            {
                if (sequenceHandler != null) sequenceHandler.TaskCompleted();
                return;
            }

            if (uiManager != null)
            {
                uiManager.ShowWorkplaceIntro();
            }
        }
        #endregion

        #region Step 02 - Tool Selection
        public void AutoDiscoverToolsAndProps()
        {
            if (validToolObjects == null) validToolObjects = new List<GameObject>();
            if (validToolObjects.Count == 0)
            {
                var pack = GameObject.Find("Tools pack");
                if (pack != null)
                {
                    for (int i = 0; i < pack.transform.childCount; i++)
                    {
                        var child = pack.transform.GetChild(i).gameObject;
                        if (child.name.ToLower().Contains("board")) continue;
                        validToolObjects.Add(child);
                    }
                }
                else
                {
                    string[] names = new string[] { "AluminiumScrapper", "Crowbar", "AluminaShovel", "Skimmer", "AluminiumHammer", "L-ShapeMakingTool", "Aluminium Tray " };
                    foreach (var n in names)
                    {
                        var go = GameObject.Find(n);
                        if (go != null) validToolObjects.Add(go);
                    }
                }
            }
        }

        public void SetupToolSelectionStep()
        {
            collectedToolIds.Clear();
            AutoDiscoverToolsAndProps();

            if (uiManager != null)
            {
                uiManager.UpdateStepDisplay(2, 27, "Tool Selection", "Walk to the tool area. Left-click each standard pot redressing tool from the board to gather your equipment.");
                uiManager.ResetInventory();
            }

            foreach (var tool in validToolObjects)
            {
                if (tool != null)
                {
                    tool.SetActive(true);
                    var col = tool.GetComponent<Collider>();
                    if (col == null)
                    {
                        var bc = tool.AddComponent<BoxCollider>();
                        bc.size = new Vector3(0.5f, 0.5f, 0.5f);
                    }
                    var inter = tool.GetComponent<global::PotRedressing.SequencerInteractable>();
                    if (inter == null) inter = tool.AddComponent<global::PotRedressing.SequencerInteractable>();
                    if (string.IsNullOrEmpty(inter.interactionId)) inter.interactionId = "tool_" + tool.name.ToLower();
                    inter.SetActiveInteractable(true);
                }
            }

            foreach (var wrongTool in wrongToolObjects)
            {
                if (wrongTool != null)
                {
                    global::PotRedressing.SequencerInteractable.WrongObjects.Add(wrongTool);
                    wrongTool.SetActive(true);
                    var inter = wrongTool.GetComponent<global::PotRedressing.SequencerInteractable>();
                    if (inter != null) inter.SetActiveInteractable(true);
                }
            }
        }

        public void OnToolSelected(string toolId, GameObject toolGo, bool isValidTool)
        {
            if (!isValidTool)
            {
                // Unsafe / wrong tool picked
                AluminiumPlant.Practice.PracticeSession.OnWrongPick(toolId);   // practice: the hint button glows (objects are not highlighted)
                PlaySFX(sfxWarning);
                if (uiManager != null)
                {
                    uiManager.ShowWarningPopup("Unsafe / Non-Standard Tool!", $"The selected item is not authorized for Pot Redressing operations. Use only certified standard tools.");
                }
                return;
            }

            if (!collectedToolIds.Contains(toolId))
            {
                collectedToolIds.Add(toolId);
                PlaySFX(sfxClick);
                if (toolGo != null) toolGo.SetActive(false);

                if (uiManager != null)
                {
                    uiManager.MarkToolCollected(toolId);
                    uiManager.SetActionPrompt(AluminiumPlant.Content.Loc.TF("Collected: {0} ({1}/7 Board Tools gathered)", toolId.ToUpper(), collectedToolIds.Count));
                }

                if (collectedToolIds.Count >= 7) // All 7 standard tools on board collected
                {
                    // Also mark stationed trolley as prepared
                    if (uiManager != null) uiManager.MarkToolCollected("trolley");

                    PlaySFX(sfxSuccess);
                    if (uiManager != null)
                    {
                        uiManager.SetActionPrompt("<b><color=#58B947>[DONE] All standard pot redressing tools collected successfully!</color></b>");
                    }
                    StartCoroutine(DelayedAdvanceTask(1.0f));
                }
            }
        }
        #endregion

        #region Step 03 - Assigned Pot Identification
        public void SetupAssignedPotStep()
        {
            if (uiManager != null)
            {
                uiManager.UpdateStepDisplay(3, 27, "Assigned Pot Identification", $"Your assigned pot for this shift is <b><color=#66CCFF>Pot {targetPotNumber}</color></b>. Walk along the potline and click on the pot number plate matching Pot {targetPotNumber}.");
                uiManager.SetActionPrompt($"Find and click Pot Number Plate: {targetPotNumber}");
            }

            if (assignedPotPlate != null)
            {
                var inter = assignedPotPlate.GetComponent<global::PotRedressing.SequencerInteractable>();
                if (inter != null) inter.SetActiveInteractable(true);
            }

            foreach (var plate in otherPotPlates)
            {
                if (plate != null)
                {
                    var inter = plate.GetComponent<global::PotRedressing.SequencerInteractable>();
                    if (inter != null) inter.SetActiveInteractable(true);
                }
            }
        }

        public void OnPotPlateClicked(string clickedPotNumber, GameObject plateGo)
        {
            if (clickedPotNumber == targetPotNumber)
            {
                PlaySFX(sfxSuccess);
                if (uiManager != null)
                {
                    uiManager.SetActionPrompt($"<b><color=#58B947>[DONE] Assigned Pot {targetPotNumber} verified successfully!</color></b>");
                }
                StartCoroutine(DelayedAdvanceTask(1.0f));
            }
            else
            {
                PlaySFX(sfxWarning);
                if (uiManager != null)
                {
                    uiManager.ShowWarningPopup("Incorrect Pot Selected!", $"You selected Pot {clickedPotNumber}. Your scheduled maintenance pot is <b>Pot {targetPotNumber}</b>.");
                }
            }
        }
        #endregion

        #region Step 04 - Pre-Work Hazard Verification
        public void SetupHazardVerificationStep()
        {
            verifiedHazards.Clear();
            if (uiManager != null)
            {
                uiManager.UpdateStepDisplay(4, 27, "Pre-Work Hazard Verification", "Inspect the surrounding work area before opening the pot. Check nearby anode change activity, overhead crane movement, and -3m level status.");
                uiManager.SetActionPrompt("Click all 3 inspection safety points around the pot area (0/3 Verified)");
            }

            foreach (var hp in hazardCheckPoints)
            {
                if (hp != null)
                {
                    hp.SetActive(true);
                    var inter = hp.GetComponent<global::PotRedressing.SequencerInteractable>();
                    if (inter != null) inter.SetActiveInteractable(true);
                }
            }
        }

        public void OnHazardPointVerified(GameObject hp, string hazardName)
        {
            if (!verifiedHazards.Contains(hp))
            {
                verifiedHazards.Add(hp);
                PlaySFX(sfxClick);
                if (hp != null)
                {
                    var inter = hp.GetComponent<global::PotRedressing.SequencerInteractable>();
                    if (inter != null) inter.SetActiveInteractable(false);
                }

                if (uiManager != null)
                {
                    uiManager.SetActionPrompt($"Verified: {hazardName} ({verifiedHazards.Count}/3 Safe)");
                }

                if (verifiedHazards.Count >= hazardCheckPoints.Count)
                {
                    PlaySFX(sfxSuccess);
                    if (uiManager != null)
                    {
                        uiManager.SetActionPrompt("[DONE] All pre-work area safety verifications completed! No active hazards.");
                    }
                    StartCoroutine(DelayedAdvanceTask(1.2f));
                }
            }
        }
        #endregion

        #region Step 05 - Verify Pot Number
        public void SetupVerifyPotNumberStep()
        {
            if (uiManager != null)
            {
                uiManager.UpdateStepDisplay(5, 27, "Verify Pot Number", $"Perform final confirmation of scheduled Pot {targetPotNumber} at the pot workstation. Left-click the pot number plate to confirm.");
                uiManager.SetActionPrompt($"Confirm Pot Number: {targetPotNumber}");
            }

            if (assignedPotPlate != null)
            {
                var inter = assignedPotPlate.GetComponent<global::PotRedressing.SequencerInteractable>();
                if (inter != null) inter.SetActiveInteractable(true);
            }
        }

        public void OnFinalPotNumberConfirmed()
        {
            PlaySFX(sfxSuccess);
            if (uiManager != null)
            {
                uiManager.SetActionPrompt($"[DONE] Final confirmation complete: Workstation scheduled for Pot {targetPotNumber}");
            }
            StartCoroutine(DelayedAdvanceTask(1.0f));
        }
        #endregion

        #region Step 06 - Open Hoods
        public void SetupOpenHoodsStep()
        {
            openHoodCount = 0;
            if (uiManager != null)
            {
                uiManager.UpdateStepDisplay(6, 27, "Open Pot Hoods", "Open only the permitted number of hoods (maximum 2 hoods). Click Door 3 first, then Door 2 to open and position safely over adjacent hood.");
                uiManager.SetActionPrompt("Click Door 3 to open first pot hood (Max 2 hoods allowed)");
            }

            if (door3_Closed != null)
            {
                var inter = door3_Closed.GetComponent<global::PotRedressing.SequencerInteractable>();
                if (inter != null) inter.SetActiveInteractable(true);
            }
        }

        public void OnHoodOpened(string hoodId)
        {
            if (openHoodCount >= MaxPermittedOpenHoods)
            {
                PlaySFX(sfxWarning);
                if (uiManager != null)
                {
                    uiManager.ShowWarningPopup("Safety Violation!", "Maximum of 2 hoods are permitted to be open simultaneously to maintain suction and avoid excessive heat exposure.");
                }
                return;
            }

            openHoodCount++;
            PlaySFX(sfxDoor);

            if (hoodId == "Door3")
            {
                if (door3_Closed != null) door3_Closed.SetActive(false);
                if (door3_Open != null) door3_Open.SetActive(true);

                if (door2_Closed != null)
                {
                    var inter = door2_Closed.GetComponent<global::PotRedressing.SequencerInteractable>();
                    if (inter != null) inter.SetActiveInteractable(true);
                }

                if (uiManager != null)
                {
                    uiManager.SetActionPrompt("Door 3 opened safely. Now click Door 2 to open second hood (1/2 open)");
                }
            }
            else if (hoodId == "Door2")
            {
                if (door2_Closed != null) door2_Closed.SetActive(false);
                if (door2_Open != null) door2_Open.SetActive(true);

                PlaySFX(sfxSuccess);
                if (uiManager != null)
                {
                    uiManager.SetActionPrompt("[DONE] Two hoods opened and positioned safely. Pot interior accessible.");
                }
                StartCoroutine(DelayedAdvanceTask(1.2f));
            }
        }
        #endregion

        #region Generic Perform / Scraping / Path Tasks (Steps 07, 08, 09, 14, 15, 18, 19, 20, 22)
        public void StartPerformTask(string taskName, string stepTitle, string stepDesc, string actionPrompt, GameObject activeArea = null, bool showCoverGauge = false)
        {
            activePerformTaskName = taskName;
            currentTaskProgress = 0f;
            isPerformingTask = true;

            if (uiManager != null)
            {
                int stepNum = GetStepNumberForTask(taskName);
                uiManager.UpdateStepDisplay(stepNum, 27, stepTitle, stepDesc);
                uiManager.SetActionPrompt(actionPrompt);
                uiManager.ShowProgressBar(true, 0f);
                uiManager.ShowCoverHeightGauge(showCoverGauge, coverCurrentHeight);
            }

            if (activeArea != null)
            {
                activeArea.SetActive(true);
            }
        }

        private float dustEmitTimer = 0f;

        private void HandlePerformTaskInput()
        {
            // Mouse Drag or Left Click on valid cleaning area advances progress
            bool isInteracting = Input.GetMouseButton(0);
            if (isInteracting)
            {
                float rate = 28f * Time.deltaTime; // Smooth progress accumulation
                currentTaskProgress = Mathf.Clamp(currentTaskProgress + rate, 0f, 100f);

                dustEmitTimer += Time.deltaTime;
                if (dustEmitTimer >= 0.16f)
                {
                    dustEmitTimer = 0f;
                    if (activePerformTaskName == "BeamTop" || activePerformTaskName == "RiserTop" ||
                        activePerformTaskName == "WebPlate" || activePerformTaskName == "RimPlate" ||
                        activePerformTaskName == "ChannelMaking")
                    {
                        if (AluminiumScraperDustController.Instance != null)
                        {
                            Vector3 pullDir = (playerController != null && playerController.playerCamera != null) ? -playerController.playerCamera.transform.forward : Vector3.back;
                            AluminiumScraperDustController.Instance.TriggerPullBurst(pullDir, 0.85f);
                        }
                    }
                }

                if (activePerformTaskName == "Levelling")
                {
                    coverCurrentHeight = Mathf.Lerp(9.5f, 6.5f, currentTaskProgress / 100f);
                    if (uiManager != null) uiManager.UpdateCoverHeightGauge(coverCurrentHeight);
                }

                if (uiManager != null)
                {
                    uiManager.UpdateProgressBar(currentTaskProgress);
                }

                if (currentTaskProgress >= 100f)
                {
                    CompleteActivePerformTask();
                }
            }
        }

        private void CompleteActivePerformTask()
        {
            isPerformingTask = false;
            PlaySFX(sfxSuccess);

            if (uiManager != null)
            {
                uiManager.ShowProgressBar(false, 100f);
                uiManager.ShowCoverHeightGauge(false, 6.5f);
                uiManager.SetActionPrompt($"<b><color=#58B947>[DONE] {activePerformTaskName} completed to 100% standard!</color></b>");
            }

            StartCoroutine(DelayedAdvanceTask(1.2f));
        }

        private int GetStepNumberForTask(string taskName)
        {
            switch (taskName)
            {
                case "BeamTop": return 7;
                case "RiserTop": return 8;
                case "WebPlate": return 9;
                case "Levelling": return 14;
                case "GapMaking": return 15;
                case "RimPlate": return 18;
                case "ChannelMaking": return 19;
                case "BreakerHole": return 20;
                case "SideWall": return 22;
                default: return 7;
            }
        }
        #endregion

        #region Step 10 - Pot Top Inspection
        private int potTopConditionsInspected = 0;
        private const int RequiredPotTopConditions = 4;

        public void SetupPotTopInspectionStep()
        {
            potTopConditionsInspected = 0;
            if (uiManager != null)
            {
                uiManager.UpdateStepDisplay(10, 27, "Pot Top Inspection", "Inspect the exposed pot area for abnormal conditions (Hard crust, bath boulders, uneven cover, flame risk). Left-click all 4 abnormal points.");
                uiManager.SetActionPrompt("Identify 4 abnormal conditions inside pot (0/4 Checked)");
            }
        }

        public void OnPotConditionInspected(string conditionName)
        {
            potTopConditionsInspected++;
            PlaySFX(sfxClick);
            if (uiManager != null)
            {
                uiManager.SetActionPrompt($"Identified: {conditionName} ({potTopConditionsInspected}/4 Checked)");
            }

            if (potTopConditionsInspected >= RequiredPotTopConditions)
            {
                PlaySFX(sfxSuccess);
                if (uiManager != null)
                {
                    uiManager.SetActionPrompt("[DONE] Pot top conditions cataloged. Proceeding to hard crust breaking.");
                }
                StartCoroutine(DelayedAdvanceTask(1.2f));
            }
        }
        #endregion

        #region Step 11 - Hard Crust Breaking
        public void SetupHardCrustBreakingStep()
        {
            crustStrikes = 0;
            if (uiManager != null)
            {
                uiManager.UpdateStepDisplay(11, 27, "Hard Crust Breaking", "Equip the Crust Breaking Hammer. Aim and left-click to deliver 5 controlled strikes onto the crust until broken.");
                uiManager.SetActionPrompt("Click crust with Hammer to strike (0/5 Strikes)");
            }

            if (hardCrustObject != null)
            {
                hardCrustObject.SetActive(true);
                var inter = hardCrustObject.GetComponent<global::PotRedressing.SequencerInteractable>();
                if (inter != null) inter.SetActiveInteractable(true);
            }
        }

        public void OnCrustStruck()
        {
            crustStrikes++;
            PlaySFX(sfxHammer);

            if (uiManager != null)
            {
                uiManager.SetActionPrompt($"Hammer Strike delivered! ({crustStrikes}/{RequiredCrustStrikes})");
            }

            if (crustStrikes >= RequiredCrustStrikes)
            {
                if (hardCrustObject != null) hardCrustObject.SetActive(false);
                foreach (var b in bathBoulders) if (b != null) b.SetActive(true);

                PlaySFX(sfxSuccess);
                if (uiManager != null)
                {
                    uiManager.SetActionPrompt("[DONE] Hard crust broken and loosened into manageable boulders!");
                }
                StartCoroutine(DelayedAdvanceTask(1.2f));
            }
        }
        #endregion

        #region Steps 12 & 13 - Boulder Removal & Trolley Placement
        public void SetupBoulderRemovalStep()
        {
            isCarryingBoulder = false;
            bouldersInTrolley = 0;

            if (uiManager != null)
            {
                uiManager.UpdateStepDisplay(12, 27, "Hard Boulder Removal", "Pick up the broken hard bath boulders. Left-click a boulder on the pot to pick it up into carry mode.");
                uiManager.SetActionPrompt("Click a bath boulder to pick it up (0/4 Removed)");
            }

            foreach (var b in bathBoulders)
            {
                if (b != null)
                {
                    b.SetActive(true);
                    var inter = b.GetComponent<global::PotRedressing.SequencerInteractable>();
                    if (inter != null) inter.SetActiveInteractable(true);
                }
            }
        }

        public void OnBoulderPicked(GameObject boulderGo)
        {
            if (isCarryingBoulder)
            {
                if (uiManager != null) uiManager.SetActionPrompt("You are already carrying a boulder! Place it in the trolley first.");
                return;
            }

            isCarryingBoulder = true;
            PlaySFX(sfxClick);
            if (boulderGo != null) boulderGo.SetActive(false);
            if (carriedBoulderVisual != null) carriedBoulderVisual.SetActive(true);

            if (uiManager != null)
            {
                uiManager.UpdateStepDisplay(13, 27, "Boulder Placement in Trolley", "Carry the boulder to the collection trolley and left-click the trolley to place it safely inside.");
                uiManager.SetActionPrompt($"Carrying Boulder. Walk to trolley and click it ({bouldersInTrolley}/{requiredBoulderCount} in Trolley)");
            }

            if (collectionTrolley != null)
            {
                var inter = collectionTrolley.GetComponent<global::PotRedressing.SequencerInteractable>();
                if (inter != null) inter.SetActiveInteractable(true);
            }
        }

        public void OnTrolleyClicked()
        {
            if (!isCarryingBoulder) return;

            isCarryingBoulder = false;
            bouldersInTrolley++;
            PlaySFX(sfxClick);
            if (carriedBoulderVisual != null) carriedBoulderVisual.SetActive(false);

            if (uiManager != null)
            {
                uiManager.SetActionPrompt($"[DONE] Boulder placed in collection trolley! ({bouldersInTrolley}/{requiredBoulderCount})");
            }

            if (bouldersInTrolley >= requiredBoulderCount)
            {
                PlaySFX(sfxSuccess);
                if (uiManager != null)
                {
                    uiManager.SetActionPrompt("[DONE] All 4 hard bath boulders safely disposed in the collection trolley!");
                }
                StartCoroutine(DelayedAdvanceTask(1.2f));
            }
            else
            {
                // Prompt to pick next boulder
                if (uiManager != null)
                {
                    uiManager.UpdateStepDisplay(12, 27, "Hard Boulder Removal", "Return to the pot and pick up the next boulder.");
                }
            }
        }
        #endregion

        #region Steps 16 & 17 - Side Flame Inspection & Control
        public void SetupSideFlameInspectionStep()
        {
            if (sideFlameObject != null) sideFlameObject.SetActive(true);

            if (uiManager != null)
            {
                uiManager.UpdateStepDisplay(16, 27, "Side Flame Inspection", "Inspect the pot edge for side flare-ups. Look along the exposed edge and left-click the side flame.");
                uiManager.SetActionPrompt("Identify and click the side flame flare-up");
            }

            if (sideFlameObject != null)
            {
                var inter = sideFlameObject.GetComponent<global::PotRedressing.SequencerInteractable>();
                if (inter != null) inter.SetActiveInteractable(true);
            }
        }

        public void OnSideFlameIdentified()
        {
            PlaySFX(sfxClick);
            if (uiManager != null)
            {
                uiManager.SetActionPrompt("[DONE] Side flame identified! Initiating emergency smothering procedure.");
            }
            StartCoroutine(DelayedAdvanceTask(1.0f));
        }

        public void SetupSideFlameControlStep()
        {
            sandPours = 0;
            if (shovelSandObject != null) shovelSandObject.SetActive(true);

            if (uiManager != null)
            {
                uiManager.UpdateStepDisplay(17, 27, "Side Flame Control", "Equip the Aluminium Shovel with cover sand. Click / drag over the flames to pour sand and extinguish.");
                uiManager.SetActionPrompt("Pour cover bath powder onto flame (0/5 Pours)");
            }
        }

        public void OnSandPouredOnFlame()
        {
            sandPours++;
            PlaySFX(sfxPour);

            if (uiManager != null)
            {
                uiManager.SetActionPrompt($"Smothering flames with cover material ({sandPours}/{RequiredSandPours})");
            }

            if (sandPours >= RequiredSandPours)
            {
                if (sideFlameObject != null) sideFlameObject.SetActive(false);
                if (shovelSandObject != null) shovelSandObject.SetActive(false);

                PlaySFX(sfxExtinguish);
                PlaySFX(sfxSuccess);

                if (uiManager != null)
                {
                    uiManager.SetActionPrompt("[DONE] Side flame completely extinguished and cover restored!");
                }
                StartCoroutine(DelayedAdvanceTask(1.5f));
            }
        }
        #endregion

        #region Step 21 - Feeder Hole & Air Burn Inspection
        public void SetupFeederHoleStep()
        {
            if (uiManager != null)
            {
                uiManager.UpdateStepDisplay(21, 27, "Feeder Hole & Air Burn Inspection", "Inspect feeder hole area for air burn or alumina deficiency. Click the feeder zone to apply cover protection.");
                uiManager.SetActionPrompt("Click feeder hole inspection point");
            }

            if (feederHoleArea != null)
            {
                var inter = feederHoleArea.GetComponent<global::PotRedressing.SequencerInteractable>();
                if (inter != null) inter.SetActiveInteractable(true);
            }
        }

        public void OnFeederHoleInspected()
        {
            PlaySFX(sfxSuccess);
            if (uiManager != null)
            {
                uiManager.SetActionPrompt("[DONE] Feeder hole cleared of blockage and alumina cover restored!");
            }
            StartCoroutine(DelayedAdvanceTask(1.2f));
        }
        #endregion

        #region Step 23 - Housekeeping
        public void SetupHousekeepingStep()
        {
            debrisClearedCount = 0;
            if (uiManager != null)
            {
                uiManager.UpdateStepDisplay(23, 27, "Workplace Housekeeping", "Clear all loose hazards, bath fragments, bamboo pieces, and scrap from the catwalk and floor.");
                uiManager.SetActionPrompt("Click loose hazards and debris around workplace to clear (0/5 Cleared)");
            }

            foreach (var d in housekeepingDebris)
            {
                if (d != null)
                {
                    d.SetActive(true);
                    var inter = d.GetComponent<global::PotRedressing.SequencerInteractable>();
                    if (inter != null) inter.SetActiveInteractable(true);
                }
            }
        }

        public void OnHousekeepingDebrisCleared(GameObject debrisGo)
        {
            debrisClearedCount++;
            PlaySFX(sfxClick);
            if (debrisGo != null) debrisGo.SetActive(false);

            if (uiManager != null)
            {
                uiManager.SetActionPrompt($"Cleared debris item ({debrisClearedCount}/5 Cleared)");
            }

            if (debrisClearedCount >= 5)
            {
                PlaySFX(sfxSuccess);
                if (uiManager != null)
                {
                    uiManager.SetActionPrompt("[DONE] All housekeeping hazards cleared from catwalk and floor!");
                }
                StartCoroutine(DelayedAdvanceTask(1.2f));
            }
        }
        #endregion

        #region Step 24 - Observation / Fault Reporting
        public void SetupFaultReportingStep()
        {
            currentFaultQuestionIndex = 0;
            if (uiManager != null)
            {
                uiManager.UpdateStepDisplay(24, 27, "Observation & Fault Reporting", "Review workplace defects encountered during pot inspection and select the correct standard operating response.");
                uiManager.ShowFaultReportingModal(faultQuestions[0]);
            }
        }

        public void OnFaultAnswerSubmitted(int selectedOption)
        {
            var currentQ = faultQuestions[currentFaultQuestionIndex];
            if (selectedOption == currentQ.correctOptionIndex)
            {
                PlaySFX(sfxSuccess);
                if (uiManager != null)
                {
                    uiManager.ShowFaultFeedback(true, currentQ.feedbackCorrect);
                }

                StartCoroutine(DelayedNextQuestionRoutine());
            }
            else
            {
                PlaySFX(sfxWarning);
                if (uiManager != null)
                {
                    uiManager.ShowFaultFeedback(false, currentQ.feedbackIncorrect);
                }
            }
        }

        private IEnumerator DelayedNextQuestionRoutine()
        {
            yield return new WaitForSeconds(2.0f);
            currentFaultQuestionIndex++;

            if (currentFaultQuestionIndex < faultQuestions.Count)
            {
                if (uiManager != null)
                {
                    uiManager.ShowFaultReportingModal(faultQuestions[currentFaultQuestionIndex]);
                }
            }
            else
            {
                if (uiManager != null)
                {
                    uiManager.CloseFaultReportingModal();
                    uiManager.SetActionPrompt("[DONE] All observation scenarios resolved with standard operating procedure!");
                }
                StartCoroutine(DelayedAdvanceTask(1.0f));
            }
        }
        #endregion

        #region Step 25 - Close and Align Hoods
        public void SetupCloseHoodsStep()
        {
            if (uiManager != null)
            {
                uiManager.UpdateStepDisplay(25, 27, "Close and Align Hoods", "Restore pot enclosure after activity. Click Door 2 first, then Door 3 to close and align flush.");
                uiManager.SetActionPrompt("Click Door 2 to close first pot hood");
            }

            if (door2_Open != null)
            {
                var inter = door2_Open.GetComponent<global::PotRedressing.SequencerInteractable>();
                if (inter != null) inter.SetActiveInteractable(true);
            }
        }

        public void OnHoodClosed(string hoodId)
        {
            PlaySFX(sfxDoor);

            if (hoodId == "Door2")
            {
                if (door2_Open != null) door2_Open.SetActive(false);
                if (door2_Closed != null) door2_Closed.SetActive(true);

                if (door3_Open != null)
                {
                    var inter = door3_Open.GetComponent<global::PotRedressing.SequencerInteractable>();
                    if (inter != null) inter.SetActiveInteractable(true);
                }

                if (uiManager != null)
                {
                    uiManager.SetActionPrompt("Door 2 closed. Now click Door 3 to close and align final hood.");
                }
            }
            else if (hoodId == "Door3")
            {
                if (door3_Open != null) door3_Open.SetActive(false);
                if (door3_Closed != null) door3_Closed.SetActive(true);

                PlaySFX(sfxSuccess);
                if (uiManager != null)
                {
                    uiManager.SetActionPrompt("[DONE] All pot hoods closed and aligned flush. Enclosure secured.");
                }
                StartCoroutine(DelayedAdvanceTask(1.2f));
            }
        }
        #endregion

        #region Step 26 - Final Inspection
        public void SetupFinalInspectionStep()
        {
            if (uiManager != null)
            {
                uiManager.UpdateStepDisplay(26, 27, "Final Quality & Safety Inspection", "Perform final verification against standard operating criteria. Check and confirm all 8 quality gates.");
                uiManager.ShowFinalInspectionModal(finalInspectionCriteria);
            }
        }

        public void OnFinalInspectionCriterionVerified(int index)
        {
            if (index >= 0 && index < finalInspectionCriteria.Count)
            {
                finalInspectionCriteria[index].isVerified = true;
                PlaySFX(sfxClick);
            }
        }

        public void OnFinalInspectionSubmitted()
        {
            bool allVerified = true;
            foreach (var c in finalInspectionCriteria)
            {
                if (!c.isVerified) { allVerified = false; break; }
            }

            if (allVerified)
            {
                PlaySFX(sfxSuccess);
                if (uiManager != null)
                {
                    uiManager.CloseFinalInspectionModal();
                    uiManager.SetActionPrompt("[DONE] Final quality inspection approved! All 8 standards verified.");
                }
                StartCoroutine(DelayedAdvanceTask(1.0f));
            }
            else
            {
                PlaySFX(sfxWarning);
                if (uiManager != null)
                {
                    uiManager.ShowWarningPopup("Inspection Incomplete", "Please verify and check all 8 inspection criteria before submitting.");
                }
            }
        }
        #endregion

        #region Step 27 - Training Completion
        public void SetupTrainingCompletionStep()
        {
            PlaySFX(sfxSuccess);
            if (uiManager != null)
            {
                uiManager.DisplayCompletion();
            }
        }
        #endregion

        private IEnumerator DelayedAdvanceTask(float delay)
        {
            if (delay > 0f) yield return new WaitForSeconds(delay);
            if (sequenceHandler != null)
            {
                sequenceHandler.TaskCompleted();
            }
        }

        public void PlaySFX(AudioClip clip)
        {
            if (clip != null && uiManager != null && uiManager.guideAudioSource != null)
            {
                uiManager.guideAudioSource.PlayOneShot(clip);
            }
        }
    }
}
