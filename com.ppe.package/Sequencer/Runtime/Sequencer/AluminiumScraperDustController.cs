using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace AluminiumPlant.PotRedressing
{
    /// <summary>
    /// Mild Aluminium Scraper Powder Dust Effect System for Pot Redressing.
    /// Triggers fine powder dust at contact locations only when scraping Hit, Hit (1), and Hit (2).
    /// Ground-contact particles disappear immediately. Dust falls mainly downward.
    /// </summary>
    public class AluminiumScraperDustController : MonoBehaviour
    {
        public static AluminiumScraperDustController Instance { get; private set; }

        [Header("Scraper Tip Reference")]
        public Transform scraperTip;
        public Vector3 localTipOffset = new Vector3(0.35f, 0f, 0f);

        [Header("Exact Hit Target Objects")]
        public Transform[] hitTargets;
        public float contactDistanceThreshold = 0.8f;

        [Header("Particle Systems")]
        public ParticleSystem tinyPowderSystem;
        public ParticleSystem mediumDustSystem;
        public ParticleSystem smokeCloudSystem;
        public List<ParticleSystem> customChildParticleSystems = new List<ParticleSystem>();

        [Header("Materials & Textures")]
        public Material powderParticleMaterial;
        public Material cloudParticleMaterial;
        private static Texture2D softParticleTexture;

        [Header("Collision Mask")]
        public LayerMask groundCollisionMask = ~0;

        [Header("Effect Scale & Intensity")]
        public float overallScale = 3.0f;
        public float hitBurstIntensity = 1.0f;
        public float pullBurstIntensity = 1.0f;

        [Header("Animation Parallel Binding")]
        public Animator boundAnimator;

        private bool isInitialized = false;
        private Coroutine activeScrapeRoutine;
        private Vector3 lastScraperPosition;
        private bool isContinuousRoutineActive = false;
        private bool isCurrentlyEmitting = false;

        private void Awake()
        {
            if (Instance == null) Instance = this;
            contactDistanceThreshold = 3.5f;
            InitializeParticleSystems();
            InitializeHitTargets();
        }

        private void OnEnable()
        {
            if (!isInitialized) InitializeParticleSystems();
            if (tinyPowderSystem != null) tinyPowderSystem.gameObject.SetActive(true);
            if (mediumDustSystem != null) mediumDustSystem.gameObject.SetActive(true);
            if (smokeCloudSystem != null) smokeCloudSystem.gameObject.SetActive(true);
        }

        private void Start()
        {
            contactDistanceThreshold = 3.5f;
            if (!isInitialized)
            {
                InitializeParticleSystems();
            }
            InitializeHitTargets();

            if (scraperTip != null)
            {
                lastScraperPosition = scraperTip.position;
            }
            else
            {
                lastScraperPosition = transform.position;
            }
        }

        public void InitializeHitTargets()
        {
            if (hitTargets != null && hitTargets.Length > 0) return;

            List<Transform> targets = new List<Transform>();
            string[] namesToFind = new string[] { "Hit", "Hit (1)", "Hit1", "Hit (2)", "Hit2" };

            foreach (string name in namesToFind)
            {
                GameObject go = GameObject.Find(name);
                if (go != null && !targets.Contains(go.transform))
                {
                    targets.Add(go.transform);
                }
            }

            GameObject hitObjParent = GameObject.Find("Hit_Object");
            if (hitObjParent != null)
            {
                foreach (Transform child in hitObjParent.transform)
                {
                    if (child.name == "Hit" || child.name == "Hit (1)" || child.name == "Hit1" ||
                        child.name == "Hit (2)" || child.name == "Hit2")
                    {
                        if (!targets.Contains(child)) targets.Add(child);
                    }
                }
            }

            hitTargets = targets.ToArray();
        }



        public GameObject scraperButtonGO;
        private bool wasAnimationPlayingInternal = false;

        public void FindScraperButton()
        {
            if (scraperButtonGO == null)
            {
                GameObject cardsContainer = GameObject.Find("CardsContainer");
                if (cardsContainer != null)
                {
                    Transform t = cardsContainer.transform.Find("Aluminium Scraper") ?? cardsContainer.transform.Find("Card_Scraper");
                    if (t != null) scraperButtonGO = t.gameObject;
                }
                if (scraperButtonGO == null)
                {
                    scraperButtonGO = GameObject.Find("Aluminium Scraper");
                }
            }
        }

        public void OnClick_StartScraperAnimation()
        {
            FindScraperButton();
            gameObject.SetActive(true);
            if (boundAnimator == null)
            {
                boundAnimator = GetComponent<Animator>() ?? GetComponentInChildren<Animator>() ?? GetComponentInParent<Animator>();
            }
            if (boundAnimator != null)
            {
                boundAnimator.enabled = true;
                boundAnimator.Play("PickScraper-Animation", 0, 0f);
            }
            wasAnimationPlayingInternal = true;
        }

        private void Update()
        {
            if (!isInitialized) return;

            // Auto-detect Animator on scraper if boundAnimator is not set
            if (boundAnimator == null)
            {
                boundAnimator = GetComponent<Animator>() ?? GetComponentInChildren<Animator>() ?? GetComponentInParent<Animator>();
            }

            bool isAnimPlaying = IsAnimatorPlaying(boundAnimator);

            // Get normalized time directly from Animator state (matches progress bar at any playback speed, e.g. 0.01)
            float normTime = -1f;
            if (isAnimPlaying && boundAnimator != null)
            {
                AnimatorStateInfo stateInfo = boundAnimator.GetCurrentAnimatorStateInfo(0);
                normTime = stateInfo.normalizedTime % 1.0f;
            }

            // Keyframe nodes 0:03 to 0:11 correspond to normalizedTime 0.20 (20%) to 0.73 (73%)
            bool isParticleActiveWindow = isAnimPlaying && (normTime >= 0.20f && normTime <= 0.73f);

            if (isAnimPlaying)
            {
                wasAnimationPlayingInternal = true;
            }

            // Handle completion: Disable both Mach-AluminiumScraper and Aluminium Scraper button when animation finishes
            if (wasAnimationPlayingInternal && (normTime >= 0.98f || !isAnimPlaying))
            {
                wasAnimationPlayingInternal = false;
                SetCustomParticleEffectsActive(false);
                if (boundAnimator != null) boundAnimator.enabled = false;
                gameObject.SetActive(false);

                FindScraperButton();
                if (scraperButtonGO != null)
                {
                    scraperButtonGO.SetActive(false);
                    UnityEngine.UI.Button btn = scraperButtonGO.GetComponent<UnityEngine.UI.Button>();
                    if (btn != null) btn.enabled = false;
                }

                if (SequenceHandler.instance != null)
                {
                    SequenceHandler.instance.TaskCompleted();
                }
            }

            // Calculate movement speed of scraper tip
            Vector3 currentPos = (scraperTip != null) ? scraperTip.position : transform.position;
            float moveSpeed = 0f;
            if (Time.deltaTime > 0f)
            {
                moveSpeed = Vector3.Distance(currentPos, lastScraperPosition) / Time.deltaTime;
            }
            lastScraperPosition = currentPos;
            bool isMoving = moveSpeed > 0.005f;

            // Contact detection strictly with Hit, Hit (1), Hit (2)
            Transform activeHitTarget = GetCurrentContactHitTarget(currentPos, out Vector3 exactContactPoint);

            bool isScrapingAtHit = (activeHitTarget != null) && (isAnimPlaying || isMoving || isContinuousRoutineActive);
            bool shouldEmitDust = isScrapingAtHit || isContinuousRoutineActive;

            if (shouldEmitDust)
            {
                if (!isCurrentlyEmitting)
                {
                    isCurrentlyEmitting = true;
                    TriggerHitBurst(currentPos, Vector3.up);
                }

                float baseRate = 35f * overallScale;
                SetEmissionRate(tinyPowderSystem, baseRate * 1.2f);
                SetEmissionRate(mediumDustSystem, baseRate * 0.8f);
                SetEmissionRate(smokeCloudSystem, baseRate * 0.5f);
            }
            else
            {
                isCurrentlyEmitting = false;
                SetEmissionRate(tinyPowderSystem, 0f);
                SetEmissionRate(mediumDustSystem, 0f);
                SetEmissionRate(smokeCloudSystem, 0f);
            }

            // Particle effect enabled continuously from 0:03 to 0:11
            SetCustomParticleEffectsActive(isParticleActiveWindow);
        }

        private Transform GetCurrentContactHitTarget(Vector3 scraperPos, out Vector3 contactPoint)
        {
            contactPoint = scraperPos;
            if (hitTargets == null || hitTargets.Length == 0) InitializeHitTargets();
            if (hitTargets == null || hitTargets.Length == 0) return null;

            Transform closest = null;
            float minSqDist = contactDistanceThreshold * contactDistanceThreshold;

            foreach (Transform t in hitTargets)
            {
                if (t == null || !t.gameObject.activeInHierarchy) continue;

                Vector3 targetPoint = t.position;
                Collider col = t.GetComponent<Collider>();
                if (col != null)
                {
                    targetPoint = col.ClosestPoint(scraperPos);
                }

                float sqDist = (scraperPos - targetPoint).sqrMagnitude;
                if (sqDist < minSqDist)
                {
                    minSqDist = sqDist;
                    closest = t;
                    contactPoint = targetPoint;
                }
            }

            return closest;
        }

        private bool IsAnimatorPlaying(Animator anim)
        {
            if (anim == null || !anim.enabled || !anim.gameObject.activeInHierarchy) return false;
            if (anim.speed == 0f) return false;

            if (anim.IsInTransition(0)) return true;

            AnimatorStateInfo stateInfo = anim.GetCurrentAnimatorStateInfo(0);
            if (stateInfo.length > 0f)
            {
                if (stateInfo.loop) return true;
                return stateInfo.normalizedTime < 1.0f;
            }
            return false;
        }

        private void SetEmissionRate(ParticleSystem ps, float rate)
        {
            if (ps == null) return;
            var emission = ps.emission;
            emission.rateOverTime = rate;
            if (rate > 0f && !ps.isPlaying)
            {
                ps.Play();
            }
        }

        public void InitializeParticleSystems()
        {
            if (isInitialized) return;

            // Find existing Scraper Tip Pivot without creating new GameObjects
            if (scraperTip == null)
            {
                scraperTip = transform.Find("ScraperTip");
                if (scraperTip == null) scraperTip = transform;
            }

            // Find existing particle systems in hierarchy without runtime creation
            if (tinyPowderSystem == null)
            {
                tinyPowderSystem = FindChildParticleSystem("TinyPowderSystem", scraperTip);
            }
            if (tinyPowderSystem != null) ConfigureTinyPowderSystem(tinyPowderSystem);

            if (mediumDustSystem == null)
            {
                mediumDustSystem = FindChildParticleSystem("MediumDustSystem", scraperTip);
            }
            if (mediumDustSystem != null) ConfigureMediumDustSystem(mediumDustSystem);

            if (smokeCloudSystem == null)
            {
                smokeCloudSystem = FindChildParticleSystem("SmokeCloudSystem", scraperTip);
            }
            if (smokeCloudSystem != null) ConfigureSmokeCloudSystem(smokeCloudSystem);

            // Auto-discover custom existing particle systems like "Scraper-ParticleEffect" or "ParticleEffect"
            FindAndRegisterCustomParticleEffects();

            isInitialized = true;
        }

        public void FindAndRegisterCustomParticleEffects()
        {
            if (customChildParticleSystems == null)
                customChildParticleSystems = new List<ParticleSystem>();

            ParticleSystem[] allChildren = GetComponentsInChildren<ParticleSystem>(true);
            foreach (ParticleSystem ps in allChildren)
            {
                if (ps != null && ps != tinyPowderSystem && ps != mediumDustSystem && ps != smokeCloudSystem)
                {
                    if (!customChildParticleSystems.Contains(ps))
                    {
                        customChildParticleSystems.Add(ps);
                    }
                }
            }

            // Also check scene for existing "Scraper-ParticleEffect" or "ParticleEffect" if not under transform
            if (customChildParticleSystems.Count == 0)
            {
                GameObject globalParticleObj = GameObject.Find("Scraper-ParticleEffect") ?? GameObject.Find("ParticleEffect");
                if (globalParticleObj != null)
                {
                    ParticleSystem ps = globalParticleObj.GetComponent<ParticleSystem>() ?? globalParticleObj.GetComponentInChildren<ParticleSystem>(true);
                    if (ps != null && !customChildParticleSystems.Contains(ps))
                    {
                        customChildParticleSystems.Add(ps);
                    }
                }
            }
        }

        private ParticleSystem FindChildParticleSystem(string name, Transform parent)
        {
            if (parent == null) return null;
            Transform existing = parent.Find(name);
            if (existing != null)
            {
                return existing.GetComponent<ParticleSystem>();
            }
            return null;
        }

        private void SetCustomParticleEffectsActive(bool active)
        {
            if (customChildParticleSystems == null) return;

            foreach (ParticleSystem ps in customChildParticleSystems)
            {
                if (ps == null) continue;

                if (active)
                {
                    if (!ps.gameObject.activeSelf) ps.gameObject.SetActive(true);
                    var emission = ps.emission;
                    emission.enabled = true;
                    if (!ps.isPlaying) ps.Play(true);
                }
                else
                {
                    var emission = ps.emission;
                    emission.enabled = false;
                    if (ps.isPlaying) ps.Stop(true, ParticleSystemStopBehavior.StopEmitting);
                }
            }
        }

        private void CreateDefaultMaterials()
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Sprites/Default") ?? Shader.Find("Particles/Standard Unlit") ?? Shader.Find("Legacy Shaders/Particles/Alpha Blended");

            if (powderParticleMaterial == null && shader != null)
            {
                powderParticleMaterial = new Material(shader);
                powderParticleMaterial.name = "Alumina_Powder_Mat";
                if (softParticleTexture != null)
                {
                    powderParticleMaterial.mainTexture = softParticleTexture;
                    if (powderParticleMaterial.HasProperty("_BaseMap")) powderParticleMaterial.SetTexture("_BaseMap", softParticleTexture);
                }
                if (powderParticleMaterial.HasProperty("_Color")) powderParticleMaterial.SetColor("_Color", new Color(0.95f, 0.95f, 0.92f, 0.75f));
                if (powderParticleMaterial.HasProperty("_BaseColor")) powderParticleMaterial.SetColor("_BaseColor", new Color(0.95f, 0.95f, 0.92f, 0.75f));
            }

            if (cloudParticleMaterial == null && shader != null)
            {
                cloudParticleMaterial = new Material(shader);
                cloudParticleMaterial.name = "Alumina_Cloud_Mat";
                if (softParticleTexture != null)
                {
                    cloudParticleMaterial.mainTexture = softParticleTexture;
                    if (cloudParticleMaterial.HasProperty("_BaseMap")) cloudParticleMaterial.SetTexture("_BaseMap", softParticleTexture);
                }
                if (cloudParticleMaterial.HasProperty("_Color")) cloudParticleMaterial.SetColor("_Color", new Color(0.92f, 0.92f, 0.90f, 0.50f));
                if (cloudParticleMaterial.HasProperty("_BaseColor")) cloudParticleMaterial.SetColor("_BaseColor", new Color(0.92f, 0.92f, 0.90f, 0.50f));
            }
        }

        #region Particle System Configurations

        private void ConfigureTinyPowderSystem(ParticleSystem ps)
        {
            var main = ps.main;
            main.playOnAwake = false;
            main.duration = 0.5f;
            main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.7f, 1.8f); // 0.7 - 1.8s lifetime
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.8f, 1.8f);   // Initial outward spread
            main.startSize = new ParticleSystem.MinMaxCurve(0.005f * overallScale, 0.015f * overallScale); // Fine powder grains
            main.startColor = new Color(0.95f, 0.95f, 0.92f, 0.75f);
            main.gravityModifier = 0.7f; // Moves downward after initial velocity
            main.simulationSpace = ParticleSystemSimulationSpace.World; // Trailing effect behind scraper

            var emission = ps.emission;
            emission.rateOverTime = 0;

            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 35f; // Outward/sideways spread
            shape.radius = 0.02f;

            var limitVelocity = ps.limitVelocityOverLifetime;
            limitVelocity.enabled = true;
            limitVelocity.dampen = 0.75f; // Gradually reduce velocity after emission
            limitVelocity.limit = 0.15f;

            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.05f; // Subtle turbulence
            noise.frequency = 0.6f;

            var colorOverLifetime = ps.colorOverLifetime;
            colorOverLifetime.enabled = true;
            Gradient grad = new Gradient();
            grad.SetKeys(
                new GradientColorKey[] { new GradientColorKey(Color.white, 0.0f), new GradientColorKey(new Color(0.9f, 0.9f, 0.88f), 1.0f) },
                new GradientAlphaKey[] { new GradientAlphaKey(0.0f, 0.0f), new GradientAlphaKey(0.75f, 0.1f), new GradientAlphaKey(0.0f, 1.0f) }
            );
            colorOverLifetime.color = grad;

            // Ground/Powder Collision: Destroy immediately on contact, no bouncing or accumulation
            var collision = ps.collision;
            collision.enabled = true;
            collision.type = ParticleSystemCollisionType.World;
            collision.mode = ParticleSystemCollisionMode.Collision3D;
            collision.lifetimeLoss = 1.0f; // Destroy immediately
            collision.bounce = 0.0f;       // No bounce

            ParticleSystemRenderer renderer = ps.GetComponent<ParticleSystemRenderer>();
            if (renderer != null && powderParticleMaterial != null)
            {
                renderer.material = powderParticleMaterial;
                renderer.renderMode = ParticleSystemRenderMode.Billboard;
            }
        }

        private void ConfigureMediumDustSystem(ParticleSystem ps)
        {
            var main = ps.main;
            main.playOnAwake = false;
            main.duration = 0.8f;
            main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.2f, 2.5f); // 1.2 - 2.5s lifetime
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.15f, 0.45f);  // Low movement speed after expansion
            main.startSize = new ParticleSystem.MinMaxCurve(0.03f * overallScale, 0.09f * overallScale); // Soft dust cloud wisps
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, 360f * Mathf.Deg2Rad);
            main.startColor = new Color(0.92f, 0.92f, 0.90f, 0.35f);
            main.gravityModifier = 0.2f; // Mild gravity
            main.simulationSpace = ParticleSystemSimulationSpace.World;

            var emission = ps.emission;
            emission.rateOverTime = 0;

            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Hemisphere;
            shape.radius = 0.025f;

            var sizeOverLifetime = ps.sizeOverLifetime;
            sizeOverLifetime.enabled = true;
            AnimationCurve sizeCurve = new AnimationCurve();
            sizeCurve.AddKey(0.0f, 0.5f);
            sizeCurve.AddKey(0.4f, 1.0f);
            sizeCurve.AddKey(1.0f, 1.6f);
            sizeOverLifetime.size = new ParticleSystem.MinMaxCurve(1.0f, sizeCurve);

            var colorOverLifetime = ps.colorOverLifetime;
            colorOverLifetime.enabled = true;
            Gradient grad = new Gradient();
            grad.SetKeys(
                new GradientColorKey[] { new GradientColorKey(Color.white, 0.0f), new GradientColorKey(new Color(0.88f, 0.88f, 0.85f), 1.0f) },
                new GradientAlphaKey[] { new GradientAlphaKey(0.0f, 0.0f), new GradientAlphaKey(0.35f, 0.15f), new GradientAlphaKey(0.0f, 1.0f) }
            );
            colorOverLifetime.color = grad;

            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.08f; // Smooth turbulence for curling eddies
            noise.frequency = 0.4f;

            var limitVelocity = ps.limitVelocityOverLifetime;
            limitVelocity.enabled = true;
            limitVelocity.dampen = 0.82f;
            limitVelocity.limit = 0.08f;

            // Ground/Powder Collision: Destroy immediately on contact
            var collision = ps.collision;
            collision.enabled = true;
            collision.type = ParticleSystemCollisionType.World;
            collision.mode = ParticleSystemCollisionMode.Collision3D;
            collision.lifetimeLoss = 1.0f; // Destroy immediately
            collision.bounce = 0.0f;

            ParticleSystemRenderer renderer = ps.GetComponent<ParticleSystemRenderer>();
            if (renderer != null && cloudParticleMaterial != null)
            {
                renderer.material = cloudParticleMaterial;
                renderer.renderMode = ParticleSystemRenderMode.Billboard;
            }
        }

        private void ConfigureSmokeCloudSystem(ParticleSystem ps)
        {
            var main = ps.main;
            main.playOnAwake = false;
            main.duration = 0.8f;
            main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.2f, 2.5f); // 1.2 - 2.5s lifetime
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.15f, 0.4f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.05f * overallScale, 0.15f * overallScale);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, 360f * Mathf.Deg2Rad);
            main.startColor = new Color(0.90f, 0.90f, 0.88f, 0.30f);
            main.gravityModifier = 0.15f; // Mild gravity
            main.simulationSpace = ParticleSystemSimulationSpace.World;

            var emission = ps.emission;
            emission.rateOverTime = 0;

            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Hemisphere;
            shape.radius = 0.03f;

            var rotationOverLifetime = ps.rotationOverLifetime;
            rotationOverLifetime.enabled = true;
            rotationOverLifetime.z = new ParticleSystem.MinMaxCurve(-25f * Mathf.Deg2Rad, 25f * Mathf.Deg2Rad);

            var sizeOverLifetime = ps.sizeOverLifetime;
            sizeOverLifetime.enabled = true;
            AnimationCurve sizeCurve = new AnimationCurve();
            sizeCurve.AddKey(0.0f, 0.4f);
            sizeCurve.AddKey(0.3f, 1.0f);
            sizeCurve.AddKey(1.0f, 1.8f);
            sizeOverLifetime.size = new ParticleSystem.MinMaxCurve(1.0f, sizeCurve);

            var colorOverLifetime = ps.colorOverLifetime;
            colorOverLifetime.enabled = true;
            Gradient grad = new Gradient();
            grad.SetKeys(
                new GradientColorKey[] { new GradientColorKey(Color.white, 0.0f), new GradientColorKey(new Color(0.88f, 0.88f, 0.85f), 1.0f) },
                new GradientAlphaKey[] { new GradientAlphaKey(0.0f, 0.0f), new GradientAlphaKey(0.30f, 0.12f), new GradientAlphaKey(0.0f, 1.0f) }
            );
            colorOverLifetime.color = grad;

            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.07f;
            noise.frequency = 0.4f;

            var limitVelocity = ps.limitVelocityOverLifetime;
            limitVelocity.enabled = true;
            limitVelocity.dampen = 0.85f;
            limitVelocity.limit = 0.05f;

            var collision = ps.collision;
            collision.enabled = true;
            collision.type = ParticleSystemCollisionType.World;
            collision.mode = ParticleSystemCollisionMode.Collision3D;
            collision.lifetimeLoss = 1.0f; // Destroy immediately
            collision.bounce = 0.0f;

            ParticleSystemRenderer renderer = ps.GetComponent<ParticleSystemRenderer>();
            if (renderer != null && cloudParticleMaterial != null)
            {
                renderer.material = cloudParticleMaterial;
                renderer.renderMode = ParticleSystemRenderMode.Billboard;
            }
        }

        #endregion

        #region Public API - Mechanical Scraping Triggers

        public void StartScrapingAnimation(Animator animator = null, float duration = 2.5f)
        {
            if (!isInitialized) InitializeParticleSystems();
            if (animator != null) boundAnimator = animator;

            if (activeScrapeRoutine != null) StopCoroutine(activeScrapeRoutine);
            activeScrapeRoutine = StartCoroutine(ContinuousScrapeRoutine(duration));
        }

        public void StopScrapingAnimation()
        {
            isContinuousRoutineActive = false;
            if (activeScrapeRoutine != null)
            {
                StopCoroutine(activeScrapeRoutine);
                activeScrapeRoutine = null;
            }
        }

        public void TriggerHitBurst(Vector3 contactPosition, Vector3 hitNormal)
        {
            if (!isInitialized) InitializeParticleSystems();

            Vector3 spawnPos = (contactPosition != Vector3.zero) ? contactPosition : scraperTip.position;
            scraperTip.position = spawnPos;

            if (tinyPowderSystem != null)
            {
                if (!tinyPowderSystem.isPlaying) tinyPowderSystem.Play();
                tinyPowderSystem.Emit(Mathf.RoundToInt(15 * hitBurstIntensity));
            }
            if (mediumDustSystem != null)
            {
                if (!mediumDustSystem.isPlaying) mediumDustSystem.Play();
                mediumDustSystem.Emit(Mathf.RoundToInt(6 * hitBurstIntensity));
            }
        }

        public void TriggerPullBurst(Vector3 pullDirection, float pullStrength = 1.0f)
        {
            if (!isInitialized) InitializeParticleSystems();

            if (pullDirection != Vector3.zero)
            {
                scraperTip.rotation = Quaternion.LookRotation(pullDirection);
            }

            int tinyCount = Mathf.RoundToInt(20 * pullBurstIntensity * pullStrength);
            int mediumCount = Mathf.RoundToInt(10 * pullBurstIntensity * pullStrength);

            if (tinyPowderSystem != null)
            {
                if (!tinyPowderSystem.isPlaying) tinyPowderSystem.Play();
                tinyPowderSystem.Emit(tinyCount);
            }
            if (mediumDustSystem != null)
            {
                if (!mediumDustSystem.isPlaying) mediumDustSystem.Play();
                mediumDustSystem.Emit(mediumCount);
            }
        }

        public void PlayFullScrapeSequence(Vector3 contactPoint, Vector3 pullDirection, float pullDelay = 0.15f, Animator anim = null)
        {
            if (anim != null) boundAnimator = anim;
            if (activeScrapeRoutine != null) StopCoroutine(activeScrapeRoutine);
            activeScrapeRoutine = StartCoroutine(FullScrapeRoutine(contactPoint, pullDirection, pullDelay));
        }

        private IEnumerator FullScrapeRoutine(Vector3 contactPoint, Vector3 pullDirection, float pullDelay)
        {
            TriggerHitBurst(contactPoint, Vector3.up);

            yield return new WaitForSeconds(pullDelay);

            TriggerPullBurst(pullDirection);
            yield return ContinuousScrapeRoutine(2.5f);
        }

        private IEnumerator ContinuousScrapeRoutine(float duration)
        {
            isContinuousRoutineActive = true;
            float elapsed = 0f;
            while (elapsed < duration || IsAnimatorPlaying(boundAnimator))
            {
                elapsed += Time.deltaTime;
                yield return null;
            }
            isContinuousRoutineActive = false;
        }

        public void AnimEvent_OnScraperHit()
        {
            TriggerHitBurst(scraperTip.position, scraperTip.forward);
        }

        public void AnimEvent_OnScraperPull()
        {
            TriggerPullBurst(-scraperTip.forward);
        }

        #endregion
    }
}
