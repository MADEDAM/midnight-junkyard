using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace MJ
{
    /// <summary>
    /// 개발용 부트스트랩.
    ///
    /// 프리팹도 씬도 스프라이트도 없이 게임을 즉시 실행하기 위한 임시 하네스다.
    /// 빈 씬에 빈 GameObject 하나 만들고 이 스크립트만 붙인 뒤 Play를 누르면 된다.
    ///
    /// 정식 UI(UIManager/HUDView/FusionPanel) 대신 OnGUI를 쓴다.
    /// 프리팹과 uGUI가 완성되면 이 파일은 삭제할 것.
    ///
    /// 사전 준비 (1분):
    ///   Edit > Project Settings > Tags and Layers 에서 태그 추가: Enemy, Boss, Scrap
    ///   (Player는 Unity 기본 태그라 이미 있음)
    /// </summary>
    public class DevBootstrap : MonoBehaviour
    {
        [Header("옵션")]
        public bool useWorker = false;
        [Tooltip("useWorker = true 일 때만 사용. 예: https://mj-fusion.xxx.workers.dev")]
        public string workerEndpoint = "";
        [Tooltip("보스까지 기다리기 싫을 때 줄여서 테스트")]
        public float bossTimeSeconds = 420f;

        // 런타임 생성물
        PlayerBaseStats baseStats;
        PartDatabase database;
        List<PartDefinition> partDefs = new List<PartDefinition>();
        GameManager game;
        PartManager partManager;
        PlayerHealth playerHealth;
        PlayerController player;
        LevelSystem levelSystem;
        WeightSystem weightSystem;
        BossController boss;
        IFusionService fusionService;

        // OnGUI 상태
        enum Ui { None, Start, LevelUp, FusionSelect, FusionInput, FusionWait, FusionResult, Result }
        Ui ui = Ui.Start;
        List<PartDefinition> levelChoices = new List<PartDefinition>();
        List<RuntimePart> fusionCandidates = new List<RuntimePart>();
        readonly List<RuntimePart> fusionSelected = new List<RuntimePart>();
        string instruction = "";
        RuntimePart fusionResult;
        FusionResultDto fusionDto;
        bool victory;

        GUIStyle box, label, title, btn;

        void Awake()
        {
            BuildSprites();
            BuildData();
            BuildScene();
        }

        // ==================================================================
        // 스프라이트 생성 (텍스처를 코드로 만든다)
        // ==================================================================

        Sprite sprSquare, sprCircle, sprCapsule, sprDiamond;

        void BuildSprites()
        {
            sprSquare = MakeSprite(32, 32, (x, y, w, h) => true);
            sprCircle = MakeSprite(32, 32, (x, y, w, h) =>
            {
                float dx = x - w / 2f + 0.5f, dy = y - h / 2f + 0.5f;
                return dx * dx + dy * dy <= (w / 2f) * (w / 2f);
            });
            sprCapsule = MakeSprite(24, 40, (x, y, w, h) =>
            {
                float dx = x - w / 2f + 0.5f;
                if (y > h * 0.25f && y < h * 0.75f) return Mathf.Abs(dx) <= w / 2f;
                float cy = y < h / 2f ? h * 0.25f : h * 0.75f;
                float dy = y - cy;
                return dx * dx + dy * dy <= (w / 2f) * (w / 2f);
            });
            sprDiamond = MakeSprite(24, 24, (x, y, w, h) =>
            {
                float dx = Mathf.Abs(x - w / 2f + 0.5f) / (w / 2f);
                float dy = Mathf.Abs(y - h / 2f + 0.5f) / (h / 2f);
                return dx + dy <= 1f;
            });
        }

        delegate bool Mask(int x, int y, int w, int h);

        Sprite MakeSprite(int w, int h, Mask mask)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Point;
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    px[y * w + x] = mask(x, y, w, h)
                        ? new Color32(255, 255, 255, 255)
                        : new Color32(0, 0, 0, 0);
            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 32f);
        }

        // ==================================================================
        // ScriptableObject 생성
        // ==================================================================

        void BuildData()
        {
            baseStats = ScriptableObject.CreateInstance<PlayerBaseStats>();

            partDefs.Add(MakePart("saw", "회전 톱날", BehaviorBase.orbit, 3, SocketId.None,
                new Color(0.3f, 0.95f, 1f),
                new AtomModifier(AtomId.damage_mult, 1.15f),
                new AtomModifier(AtomId.radius_mult, 1.1f)));

            partDefs.Add(MakePart("nailgun", "못 발사기", BehaviorBase.projectile, 2, SocketId.RightArm,
                new Color(1f, 0.7f, 0.2f),
                new AtomModifier(AtomId.projectile_count, 1f),
                new AtomModifier(AtomId.attack_speed_mult, 1.15f)));

            partDefs.Add(MakePart("flamer", "폐유 화염방사기", BehaviorBase.flamethrower, 3, SocketId.RightArm,
                new Color(1f, 0.5f, 0.15f),
                new AtomModifier(AtomId.burn_dps, 6f),
                new AtomModifier(AtomId.radius_mult, 1.3f),
                new AtomModifier(AtomId.damage_mult, 0.85f)));

            partDefs.Add(MakePart("coil", "전기 코일", BehaviorBase.chain_lightning, 4, SocketId.Back,
                new Color(0.4f, 0.8f, 1f),
                new AtomModifier(AtomId.chain, 2f),
                new AtomModifier(AtomId.damage_mult, 1.1f),
                new AtomModifier(AtomId.cooldown_mult, 0.9f)));

            partDefs.Add(MakePart("hammer", "로켓 해머", BehaviorBase.frontal_slam, 5, SocketId.RightArm,
                new Color(1f, 0.55f, 0.2f),
                new AtomModifier(AtomId.damage_mult, 1.6f),
                new AtomModifier(AtomId.knockback_mult, 2.2f),
                new AtomModifier(AtomId.attack_speed_mult, 0.7f)));

            partDefs.Add(MakePart("plate", "장갑판", BehaviorBase.passive_armor, 5, SocketId.Back,
                new Color(0.7f, 0.7f, 0.75f),
                new AtomModifier(AtomId.armor_add, 8f),
                new AtomModifier(AtomId.max_hp_add, 40f),
                new AtomModifier(AtomId.move_speed_mult, 0.92f)));

            partDefs.Add(MakePart("thruster", "불량 추진기", BehaviorBase.dash_trigger, 2, SocketId.Back,
                new Color(1f, 0.6f, 0.3f),
                new AtomModifier(AtomId.move_speed_mult, 1.15f),
                new AtomModifier(AtomId.dash_cd_mult, 0.8f)));

            partDefs.Add(MakePart("battery", "과부하 배터리", BehaviorBase.passive_armor, 3, SocketId.Head,
                new Color(1f, 0.35f, 0.35f),
                new AtomModifier(AtomId.damage_mult, 1.35f),
                new AtomModifier(AtomId.attack_speed_mult, 1.2f),
                new AtomModifier(AtomId.max_hp_add, -25f)));

            database = ScriptableObject.CreateInstance<PartDatabase>();
            database.allParts = new List<PartDefinition>(partDefs);
        }

        PartDefinition MakePart(string id, string name, BehaviorBase b, int weight,
                                SocketId socket, Color glow, params AtomModifier[] atoms)
        {
            var p = ScriptableObject.CreateInstance<PartDefinition>();
            p.partId = id;
            p.displayName = name;
            p.roleText = "";
            p.behavior = b;
            p.weight = weight;
            p.socket = socket;
            p.glowColor = glow;
            p.atoms = new List<AtomModifier>(atoms);
            return p;
        }

        EnemyDefinition MakeEnemy(EnemyKind kind, string name, float hp, float spd,
                                  float dmg, float interval, int scrap, float scaleTo)
        {
            var e = ScriptableObject.CreateInstance<EnemyDefinition>();
            e.kind = kind; e.displayName = name;
            e.maxHp = hp; e.moveSpeed = spd;
            e.contactDamage = dmg; e.contactInterval = interval;
            e.scrapValue = scrap; e.dropChance = 1f;
            e.hpScale = AnimationCurve.Linear(0, 1, 420, scaleTo);
            return e;
        }

        // ==================================================================
        // 씬 구성
        // ==================================================================

        void BuildScene()
        {
            Physics2D.gravity = Vector2.zero;

            // ---- 카메라 ----
            var camGo = Camera.main != null ? Camera.main.gameObject : new GameObject("Main Camera");
            var cam = camGo.GetComponent<Camera>() ?? camGo.AddComponent<Camera>();
            camGo.tag = "MainCamera";
            cam.orthographic = true;
            cam.orthographicSize = 6.5f;
            cam.backgroundColor = new Color(0.09f, 0.11f, 0.14f);
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.transform.position = new Vector3(0, 0, -10);
            camGo.AddComponent<ScreenShake>();

            // ---- 바닥 ----
            var floor = new GameObject("Floor");
            var fsr = floor.AddComponent<SpriteRenderer>();
            fsr.sprite = sprSquare;
            fsr.color = new Color(0.15f, 0.17f, 0.2f);
            fsr.sortingOrder = -100;
            floor.transform.localScale = new Vector3(60, 60, 1);

            // ---- 시스템 ----
            var systems = new GameObject("Systems");
            game = systems.AddComponent<GameManager>();
            game.bossTime = bossTimeSeconds;
            levelSystem = systems.AddComponent<LevelSystem>();
            systems.AddComponent<HitStop>();
            systems.AddComponent<FusionLogger>();

            if (useWorker && !string.IsNullOrEmpty(workerEndpoint))
            {
                var w = systems.AddComponent<WorkerFusionService>();
                w.endpoint = workerEndpoint;
                fusionService = w;
            }
            else
            {
                fusionService = systems.AddComponent<MockFusionService>();
            }

            // ---- 투사체 프리팹 ----
            var projPrefab = BuildProjectilePrefab();
            var enemyProjPrefab = BuildEnemyProjectilePrefab();
            var scrapPrefab = BuildScrapPrefab();
            var orbitPrefab = BuildOrbitPrefab();

            // ---- 고철 스포너 ----
            var scrapSpawnerGo = new GameObject("ScrapSpawner");
            var ss = scrapSpawnerGo.AddComponent<ScrapSpawner>();
            ss.scrapPrefab = scrapPrefab;
            ss.poolSize = 200;

            // ---- 플레이어 ----
            BuildPlayer(projPrefab, orbitPrefab);

            // ---- 카메라 팔로우 ----
            var follow = camGo.AddComponent<CameraFollow>();
            follow.target = player.transform;

            // ---- 적 ----
            BuildSpawner(enemyProjPrefab);

            // ---- 보스 ----
            BuildBoss();

            // ---- GameManager 연결 ----
            game.player = player;
            game.playerHealth = playerHealth;
            game.partManager = partManager;
            game.boss = boss;
            game.ui = null;     // OnGUI를 쓰므로 UIManager 없음

            // ---- 이벤트 ----
            levelSystem.OnLevelUp += OnLevelUp;
            levelSystem.OnFusionLevel += OnFusionLevel;
            playerHealth.OnDeath += () => { victory = false; ui = Ui.Result; };
            boss.OnBossDefeated += () => { victory = true; ui = Ui.Result; };
        }

        Projectile BuildProjectilePrefab()
        {
            var go = new GameObject("Projectile");
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprDiamond;
            sr.color = new Color(1f, 0.9f, 0.5f);
            sr.sortingOrder = 5;
            go.transform.localScale = new Vector3(0.5f, 0.3f, 1);

            var col = go.AddComponent<CircleCollider2D>();
            col.isTrigger = true;
            col.radius = 0.35f;

            var p = go.AddComponent<Projectile>();
            p.sprite = sr;
            go.SetActive(false);
            return p;
        }

        EnemyProjectile BuildEnemyProjectilePrefab()
        {
            var go = new GameObject("EnemyProjectile");
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprCircle;
            sr.color = new Color(1f, 0.4f, 0.3f);
            sr.sortingOrder = 5;
            go.transform.localScale = Vector3.one * 0.35f;

            var col = go.AddComponent<CircleCollider2D>();
            col.isTrigger = true;
            col.radius = 0.5f;

            var rb = go.AddComponent<Rigidbody2D>();
            rb.bodyType = RigidbodyType2D.Kinematic;

            var p = go.AddComponent<EnemyProjectile>();
            go.SetActive(false);
            return p;
        }

        ScrapPickup BuildScrapPrefab()
        {
            var go = new GameObject("Scrap");
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprDiamond;
            sr.color = new Color(0.3f, 1f, 0.9f);
            sr.sortingOrder = 2;
            go.transform.localScale = Vector3.one * 0.35f;

            var s = go.AddComponent<ScrapPickup>();
            go.SetActive(false);
            return s;
        }

        OrbitPart BuildOrbitPrefab()
        {
            var go = new GameObject("OrbitPart");
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprSquare;
            sr.color = new Color(0.3f, 0.95f, 1f);
            sr.sortingOrder = 6;
            go.transform.localScale = Vector3.one * 0.45f;

            var col = go.AddComponent<CircleCollider2D>();
            col.isTrigger = true;
            col.radius = 0.6f;

            var rb = go.AddComponent<Rigidbody2D>();
            rb.bodyType = RigidbodyType2D.Kinematic;

            var o = go.AddComponent<OrbitPart>();
            o.sprite = sr;
            go.SetActive(false);
            return o;
        }

        void BuildPlayer(Projectile projPrefab, OrbitPart orbitPrefab)
        {
            var go = new GameObject("Player");
            go.tag = "Player";

            var body = new GameObject("Body");
            body.transform.SetParent(go.transform, false);
            var bsr = body.AddComponent<SpriteRenderer>();
            bsr.sprite = sprCapsule;
            bsr.color = new Color(1f, 0.75f, 0.2f);
            bsr.sortingOrder = 10;

            var aim = new GameObject("AimPivot");
            aim.transform.SetParent(go.transform, false);
            var muzzle = new GameObject("Muzzle");
            muzzle.transform.SetParent(aim.transform, false);
            muzzle.transform.localPosition = new Vector3(0.7f, 0, 0);

            var muzzleSr = muzzle.AddComponent<SpriteRenderer>();
            muzzleSr.sprite = sprSquare;
            muzzleSr.color = new Color(0.9f, 0.9f, 0.9f);
            muzzleSr.sortingOrder = 11;
            muzzle.transform.localScale = Vector3.one * 0.22f;

            var sockets = new GameObject("Sockets");
            sockets.transform.SetParent(go.transform, false);
            var sR = NewChild(sockets.transform, "Socket_RightArm", new Vector2(0.35f, 0f));
            var sL = NewChild(sockets.transform, "Socket_LeftArm", new Vector2(-0.35f, 0f));
            var sB = NewChild(sockets.transform, "Socket_Back", new Vector2(0f, 0.25f));
            var sH = NewChild(sockets.transform, "Socket_Head", new Vector2(0f, 0.5f));

            var orbitRoot = new GameObject("OrbitRoot");
            orbitRoot.transform.SetParent(go.transform, false);

            var rb = go.AddComponent<Rigidbody2D>();
            rb.bodyType = RigidbodyType2D.Kinematic;
            rb.gravityScale = 0;
            rb.freezeRotation = true;

            var col = go.AddComponent<CircleCollider2D>();
            col.isTrigger = true;
            col.radius = 0.4f;

            weightSystem = go.AddComponent<WeightSystem>();

            var visual = go.AddComponent<PlayerVisual>();
            visual.bodyRenderer = bsr;
            visual.socketRightArm = sR;
            visual.socketLeftArm = sL;
            visual.socketBack = sB;
            visual.socketHead = sH;
            visual.orbitRoot = orbitRoot.transform;
            visual.orbitPartPrefab = orbitPrefab;
            visual.tiers = new[]
            {
                new PlayerVisual.TierVisual { bodySprite = sprCapsule, scale = 1.0f,
                    rightArmOffset = new Vector2(0.35f,0), leftArmOffset = new Vector2(-0.35f,0),
                    backOffset = new Vector2(0,0.25f), headOffset = new Vector2(0,0.5f) },
                new PlayerVisual.TierVisual { bodySprite = sprCapsule, scale = 1.25f,
                    rightArmOffset = new Vector2(0.45f,0), leftArmOffset = new Vector2(-0.45f,0),
                    backOffset = new Vector2(0,0.3f), headOffset = new Vector2(0,0.6f) },
                new PlayerVisual.TierVisual { bodySprite = sprSquare, scale = 1.55f,
                    rightArmOffset = new Vector2(0.55f,0), leftArmOffset = new Vector2(-0.55f,0),
                    backOffset = new Vector2(0,0.35f), headOffset = new Vector2(0,0.7f) },
            };

            player = go.AddComponent<PlayerController>();
            player.baseStats = baseStats;
            player.aimPivot = aim.transform;
            player.bodyRenderer = bsr;
            player.weight = weightSystem;

            playerHealth = go.AddComponent<PlayerHealth>();
            playerHealth.player = player;
            playerHealth.baseStats = baseStats;
            playerHealth.bodyRenderer = bsr;
            playerHealth.weight = weightSystem;

            partManager = go.AddComponent<PartManager>();
            partManager.player = player;
            partManager.weight = weightSystem;
            partManager.visual = visual;
            partManager.database = database;
            player.partManager = partManager;

            var weapon = go.AddComponent<WeaponController>();
            weapon.player = player;
            weapon.health = playerHealth;
            weapon.baseStats = baseStats;
            weapon.muzzle = muzzle.transform;
            weapon.projectilePrefab = projPrefab;
        }

        Transform NewChild(Transform parent, string name, Vector2 pos)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            return go.transform;
        }

        void BuildSpawner(EnemyProjectile enemyProj)
        {
            var go = new GameObject("EnemySpawner");
            var sp = go.AddComponent<EnemySpawner>();

            var wt = ScriptableObject.CreateInstance<WaveTable>();
            wt.maxAlive = 150;
            wt.spawnRadius = 13f;
            wt.entries = new List<WaveTable.Entry>
            {
                new WaveTable.Entry { kind = EnemyKind.Rat, startTime = 0f,
                    ratePerSecond = AnimationCurve.Linear(0, 2f, 420, 9f) },
                new WaveTable.Entry { kind = EnemyKind.Rammer, startTime = 60f,
                    ratePerSecond = AnimationCurve.Linear(60, 0.2f, 420, 1.4f) },
                new WaveTable.Entry { kind = EnemyKind.Drone, startTime = 180f,
                    ratePerSecond = AnimationCurve.Linear(180, 0.3f, 420, 1.2f) },
            };
            sp.waveTable = wt;

            sp.prefabs = new List<EnemySpawner.Prefabs>
            {
                new EnemySpawner.Prefabs { kind = EnemyKind.Rat,
                    prefab = BuildRat(), prewarm = 60 },
                new EnemySpawner.Prefabs { kind = EnemyKind.Rammer,
                    prefab = BuildRammer(), prewarm = 15 },
                new EnemySpawner.Prefabs { kind = EnemyKind.Drone,
                    prefab = BuildDrone(enemyProj), prewarm = 15 },
            };
        }

        GameObject NewEnemyGo(string name, Sprite spr, Color c, float scale, float radius)
        {
            var go = new GameObject(name);
            go.tag = "Enemy";
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = spr; sr.color = c; sr.sortingOrder = 8;
            go.transform.localScale = Vector3.one * scale;

            var col = go.AddComponent<CircleCollider2D>();
            col.isTrigger = true; col.radius = radius;

            var rb = go.AddComponent<Rigidbody2D>();
            rb.bodyType = RigidbodyType2D.Kinematic;
            rb.gravityScale = 0;
            return go;
        }

        EnemyBase BuildRat()
        {
            var go = NewEnemyGo("Enemy_Rat", sprCircle, new Color(0.85f, 0.3f, 0.28f), 0.6f, 0.5f);
            var e = go.AddComponent<EnemyChaser>();
            e.definition = MakeEnemy(EnemyKind.Rat, "고철 쥐", 20, 2.4f, 8, 0.6f, 1, 3.2f);
            e.sprite = go.GetComponent<SpriteRenderer>();
            go.SetActive(false);
            return e;
        }

        EnemyBase BuildRammer()
        {
            var go = NewEnemyGo("Enemy_Rammer", sprSquare, new Color(0.9f, 0.45f, 0.2f), 0.9f, 0.5f);

            var warn = new GameObject("WarningLine");
            warn.transform.SetParent(go.transform, false);
            var wsr = warn.AddComponent<SpriteRenderer>();
            wsr.sprite = sprSquare;
            wsr.color = new Color(1f, 0.2f, 0.2f, 0.45f);
            wsr.sortingOrder = 1;
            warn.transform.localPosition = new Vector3(4f, 0, 0);
            warn.transform.localScale = new Vector3(8f, 0.35f, 1f);
            warn.SetActive(false);

            var e = go.AddComponent<EnemyRammer>();
            e.definition = MakeEnemy(EnemyKind.Rammer, "압축기", 70, 1.9f, 18, 1.2f, 3, 2.8f);
            e.sprite = go.GetComponent<SpriteRenderer>();
            e.warningLine = warn;
            go.SetActive(false);
            return e;
        }

        EnemyBase BuildDrone(EnemyProjectile proj)
        {
            var go = NewEnemyGo("Enemy_Drone", sprCircle, new Color(0.8f, 0.35f, 0.5f), 0.75f, 0.5f);

            var muzzle = new GameObject("Muzzle");
            muzzle.transform.SetParent(go.transform, false);

            var e = go.AddComponent<EnemyDrone>();
            e.definition = MakeEnemy(EnemyKind.Drone, "용접 드론", 45, 2.1f, 6, 0.8f, 2, 2.4f);
            e.sprite = go.GetComponent<SpriteRenderer>();
            e.projectilePrefab = proj;
            e.muzzle = muzzle.transform;
            go.SetActive(false);
            return e;
        }

        void BuildBoss()
        {
            var go = new GameObject("Boss");
            boss = go.AddComponent<BossController>();

            var root = new GameObject("BossRoot");
            root.transform.SetParent(go.transform, false);
            root.tag = "Boss";

            var sr = root.AddComponent<SpriteRenderer>();
            sr.sprite = sprSquare;
            sr.color = new Color(0.75f, 0.2f, 0.25f);
            sr.sortingOrder = 9;
            root.transform.localScale = Vector3.one * 2.6f;

            var col = root.AddComponent<CircleCollider2D>();
            col.isTrigger = true;
            col.radius = 0.6f;

            var rb = root.AddComponent<Rigidbody2D>();
            rb.bodyType = RigidbodyType2D.Kinematic;

            var telegraph = new GameObject("ChargeTelegraph");
            telegraph.transform.SetParent(root.transform, false);
            var tsr = telegraph.AddComponent<SpriteRenderer>();
            tsr.sprite = sprSquare;
            tsr.color = new Color(1f, 0.2f, 0.2f, 0.4f);
            tsr.sortingOrder = 1;
            telegraph.transform.localPosition = new Vector3(2.5f, 0, 0);
            telegraph.transform.localScale = new Vector3(5f, 0.4f, 1f);
            telegraph.SetActive(false);

            boss.sprite = sr;
            boss.bossRoot = root;
            boss.chargeTelegraph = telegraph;
            boss.hazardPrefab = BuildHazard();
            go.transform.position = new Vector3(0, 8, 0);
        }

        GameObject BuildHazard()
        {
            var go = new GameObject("HazardZone");
            var warn = new GameObject("Warning");
            warn.transform.SetParent(go.transform, false);
            var wsr = warn.AddComponent<SpriteRenderer>();
            wsr.sprite = sprCircle;
            wsr.color = new Color(1f, 0.3f, 0.2f, 0.25f);
            wsr.sortingOrder = 1;

            var act = new GameObject("Active");
            act.transform.SetParent(go.transform, false);
            var asr = act.AddComponent<SpriteRenderer>();
            asr.sprite = sprCircle;
            asr.color = new Color(1f, 0.25f, 0.15f, 0.6f);
            asr.sortingOrder = 1;
            asr.enabled = false;

            go.transform.localScale = Vector3.one * 2.2f;

            var col = go.AddComponent<CircleCollider2D>();
            col.isTrigger = true;
            col.radius = 0.5f;

            var rb = go.AddComponent<Rigidbody2D>();
            rb.bodyType = RigidbodyType2D.Kinematic;

            var h = go.AddComponent<HazardZone>();
            h.warning = wsr;
            h.active = asr;
            go.SetActive(false);
            return go;
        }

        // ==================================================================
        // 게임 흐름
        // ==================================================================

        void OnLevelUp(int lv)
        {
            levelChoices = database.Draw(3);
            ui = Ui.LevelUp;
            game.SetState(GameState.LevelUp);
        }

        void OnFusionLevel(int lv)
        {
            if (!partManager.CanStartFusion())
            {
                partManager.DeferFusion();
                OnLevelUp(lv);
                return;
            }
            fusionCandidates = partManager.BaseParts;
            fusionSelected.Clear();
            instruction = "";
            ui = Ui.FusionSelect;
            game.SetState(GameState.Fusion);
        }

        void Resume()
        {
            if (partManager.TryConsumePendingFusion()) { OnFusionLevel(-1); return; }
            ui = Ui.None;
            game.SetState(game.Elapsed >= game.bossTime ? GameState.Boss : GameState.Playing);
        }

        IEnumerator RunFusion()
        {
            ui = Ui.FusionWait;

            var a = fusionSelected[0];
            var b = fusionSelected[1];
            if (string.CompareOrdinal(a.partId, b.partId) > 0) { var t = a; a = b; b = t; }

            var req = new FusionRequestDto
            {
                schemaVersion = "1",
                partA = Sum(a),
                partB = Sum(b),
                weightTier = weightSystem.TierKey,
                userInput = instruction,
                lastFusionSummary = null
            };

            var rec = FusionLogger.Instance != null ? FusionLogger.Instance.Begin(instruction) : null;
            FusionResultDto dto = null;
            yield return StartCoroutine(fusionService.Fuse(req, r => dto = r));

            if (dto == null) dto = FusionFallback.Build(req, "no_result");

            string validation = "ok";
            if (!FusionValidator.TryBuild(dto, out fusionResult, out string err))
            {
                validation = err;
                dto = FusionFallback.Build(req, "validation:" + err);
                FusionValidator.TryBuild(dto, out fusionResult, out _);
            }
            fusionDto = dto;
            FusionLogger.Instance?.Complete(rec, dto, validation);

            ui = Ui.FusionResult;
        }

        PartSummaryDto Sum(RuntimePart p) => new PartSummaryDto
        {
            id = p.partId, name = p.displayName,
            behavior = p.behavior.ToString(), role = p.flavor, weight = p.weight
        };

        // ==================================================================
        // OnGUI (임시 UI — 정식 uGUI가 완성되면 이 아래 전부 삭제)
        // ==================================================================

        void EnsureStyles()
        {
            if (box != null) return;
            box = new GUIStyle(GUI.skin.box) { fontSize = 14, alignment = TextAnchor.UpperLeft, padding = new RectOffset(12, 12, 10, 10) };
            label = new GUIStyle(GUI.skin.label) { fontSize = 14 };
            title = new GUIStyle(GUI.skin.label) { fontSize = 22, fontStyle = FontStyle.Bold };
            btn = new GUIStyle(GUI.skin.button) { fontSize = 14 };
        }

        void OnGUI()
        {
            EnsureStyles();

            switch (ui)
            {
                case Ui.Start: DrawStart(); break;
                case Ui.LevelUp: DrawLevelUp(); break;
                case Ui.FusionSelect: DrawFusionSelect(); break;
                case Ui.FusionInput: DrawFusionInput(); break;
                case Ui.FusionWait: DrawFusionWait(); break;
                case Ui.FusionResult: DrawFusionResult(); break;
                case Ui.Result: DrawResult(); break;
                default: DrawHud(); break;
            }
        }

        void DrawStart()
        {
            var r = Center(460, 240);
            GUI.Box(r, "", box);
            GUILayout.BeginArea(new Rect(r.x + 24, r.y + 20, r.width - 48, r.height - 40));
            GUILayout.Label("심야폐기장", title);
            GUILayout.Space(6);
            GUILayout.Label("WASD 이동 · 마우스 조준 · 공격 자동", label);
            GUILayout.Label("Space 대시 · 우클릭 긴급 부품 배출 · Esc 일시정지", label);
            GUILayout.Space(10);
            GUILayout.Label("적을 처치해 고철을 모으고, 부품을 붙여 강해지되\n무거워지는 것을 관리하세요. 레벨 4·8·12에 융합이 발생합니다.", label);
            GUILayout.Space(14);
            if (GUILayout.Button("클릭해서 시작", btn, GUILayout.Height(38)))
            {
                ui = Ui.None;
                game.BeginRun();
            }
            GUILayout.EndArea();
        }

        void DrawHud()
        {
            float hp = playerHealth.CurrentHp, max = playerHealth.MaxHp;
            float remain = Mathf.Max(0f, game.bossTime - game.Elapsed);

            GUI.Box(new Rect(10, 10, 300, 118), "", box);
            GUILayout.BeginArea(new Rect(22, 20, 280, 110));
            GUILayout.Label($"체력  {Mathf.CeilToInt(hp)} / {Mathf.CeilToInt(max)}", label);
            GUILayout.Label($"레벨  {levelSystem.Level}   고철 {levelSystem.Scrap}/{levelSystem.Required}", label);
            GUILayout.Label($"무게  {weightSystem.TierLabel}  ({weightSystem.TotalWeight})", label);
            GUILayout.Label($"대시  {(player.DashCooldown01 >= 1f ? "준비" : $"{player.DashCooldown01 * 100f:F0}%")}", label);
            GUILayout.EndArea();

            var t = new GUIStyle(title) { alignment = TextAnchor.MiddleCenter };
            GUI.Label(new Rect(Screen.width / 2f - 100, 14, 200, 34),
                game.State == GameState.Boss ? "보스전" :
                $"{Mathf.FloorToInt(remain / 60f)}:{Mathf.FloorToInt(remain % 60f):00}", t);

            if (game.State == GameState.Boss)
            {
                GUI.Box(new Rect(Screen.width / 2f - 200, 52, 400, 26), "", box);
                GUI.Box(new Rect(Screen.width / 2f - 198, 54, 396 * boss.Hp01, 22), "");
                GUI.Label(new Rect(Screen.width / 2f - 190, 54, 380, 22),
                    $"폐기장 관리자 — {(boss.CurrentPhase == BossController.Phase.Two ? "압축" : "수거")}", label);
            }

            // 장착 부품
            var parts = partManager.Parts;
            if (parts.Count > 0)
            {
                GUI.Box(new Rect(10, Screen.height - 46, Screen.width - 20, 36), "", box);
                var names = new List<string>();
                foreach (var p in parts) names.Add(p.isFused ? $"[{p.displayName}]" : p.displayName);
                GUI.Label(new Rect(22, Screen.height - 38, Screen.width - 40, 24),
                    "장착: " + string.Join("  ·  ", names), label);
            }

            if (AtomApplier.LastClamped.Count > 0)
                GUI.Label(new Rect(10, 134, 400, 24),
                    "출력 제한: " + string.Join(", ", AtomApplier.LastClamped), label);
        }

        void DrawLevelUp()
        {
            var r = Center(760, 300);
            GUI.Box(r, "", box);
            GUILayout.BeginArea(new Rect(r.x + 20, r.y + 16, r.width - 40, r.height - 32));
            GUILayout.Label("부품 회수 — 하나를 선택하세요", title);
            GUILayout.Space(10);
            GUILayout.BeginHorizontal();
            for (int i = 0; i < levelChoices.Count; i++)
            {
                var def = levelChoices[i];
                GUILayout.BeginVertical(GUI.skin.box, GUILayout.Width(230), GUILayout.Height(200));
                GUILayout.Label(def.displayName, new GUIStyle(label) { fontStyle = FontStyle.Bold });
                GUILayout.Label($"무게 {def.weight}   행동 {def.behavior}", label);
                GUILayout.Space(6);
                foreach (var a in def.atoms) GUILayout.Label("· " + AtomUtil.Describe(a), label);
                GUILayout.FlexibleSpace();
                if (GUILayout.Button("장착", btn, GUILayout.Height(32)))
                {
                    partManager.Equip(def);
                    Resume();
                }
                GUILayout.EndVertical();
            }
            GUILayout.EndHorizontal();
            GUILayout.EndArea();
        }

        void DrawFusionSelect()
        {
            var r = Center(700, 380);
            GUI.Box(r, "", box);
            GUILayout.BeginArea(new Rect(r.x + 20, r.y + 16, r.width - 40, r.height - 32));
            GUILayout.Label("부품 융합", title);
            GUILayout.Label($"융합할 기본 부품을 2개 선택하세요  ({fusionSelected.Count}/2)", label);
            GUILayout.Space(10);

            foreach (var p in fusionCandidates)
            {
                bool sel = fusionSelected.Contains(p);
                GUILayout.BeginHorizontal();
                if (GUILayout.Button(sel ? "■" : "□", btn, GUILayout.Width(36), GUILayout.Height(26)))
                {
                    if (sel) fusionSelected.Remove(p);
                    else if (fusionSelected.Count < 2) fusionSelected.Add(p);
                }
                GUILayout.Label($"{p.displayName}   무게 {p.weight}   행동 {p.behavior}", label);
                GUILayout.EndHorizontal();
            }

            GUILayout.FlexibleSpace();
            GUI.enabled = fusionSelected.Count == 2;
            if (GUILayout.Button("다음", btn, GUILayout.Height(34))) ui = Ui.FusionInput;
            GUI.enabled = true;
            GUILayout.EndArea();
        }

        void DrawFusionInput()
        {
            var r = Center(700, 330);
            GUI.Box(r, "", box);
            GUILayout.BeginArea(new Rect(r.x + 20, r.y + 16, r.width - 40, r.height - 32));
            GUILayout.Label("어떤 부품으로 만들고 싶습니까?", title);
            GUILayout.Space(4);
            GUILayout.Label($"{fusionSelected[0].displayName}  +  {fusionSelected[1].displayName}", label);
            GUILayout.Space(12);

            GUI.SetNextControlName("instr");
            instruction = GUILayout.TextField(instruction, 40, GUILayout.Height(34));
            GUILayout.Label($"{instruction.Length} / 40", label);

            GUILayout.Space(6);
            GUILayout.Label("예) 무게를 줄이고 사거리를 포기해", label);
            GUILayout.Label("예) 느려도 좋으니 한 방을 강하게", label);
            GUILayout.Label("예) 빠르면서 무겁게        ← 모순 지시 테스트", label);

            GUILayout.FlexibleSpace();
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("융합 실행", btn, GUILayout.Height(34))) StartCoroutine(RunFusion());
            if (GUILayout.Button("지시 없이 융합", btn, GUILayout.Height(34)))
            {
                instruction = "";
                StartCoroutine(RunFusion());
            }
            GUILayout.EndHorizontal();
            GUILayout.EndArea();
        }

        void DrawFusionWait()
        {
            var r = Center(520, 160);
            GUI.Box(r, "", box);
            int dots = Mathf.FloorToInt(Time.unscaledTime * 2f) % 4;
            var t = new GUIStyle(title) { alignment = TextAnchor.MiddleCenter };
            GUI.Label(new Rect(r.x, r.y + 55, r.width, 40),
                "관리자 시스템이 형상을 계산 중" + new string('.', dots), t);
        }

        void DrawFusionResult()
        {
            var r = Center(560, 340);
            GUI.Box(r, "", box);
            GUILayout.BeginArea(new Rect(r.x + 22, r.y + 18, r.width - 44, r.height - 36));

            GUILayout.Label(fusionResult.displayName, title);
            GUILayout.Label(fusionResult.flavor, label);
            GUILayout.Space(8);
            GUILayout.Label($"행동  {fusionResult.behavior}      무게  {fusionResult.weight}", label);
            GUILayout.Space(8);
            foreach (var a in fusionResult.atoms) GUILayout.Label("· " + AtomUtil.Describe(a), label);

            if (fusionDto != null && fusionDto.isFallback)
            {
                GUILayout.Space(8);
                GUILayout.Label(FusionFallback.DisplayMessage,
                    new GUIStyle(label) { normal = { textColor = new Color(1f, 0.7f, 0.3f) } });
            }

            GUILayout.FlexibleSpace();
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("장착", btn, GUILayout.Height(34)))
            {
                partManager.ApplyFusion(fusionSelected[0], fusionSelected[1], fusionResult);
                Resume();
            }
            if (GUILayout.Button("폐기 (고철 20% 회수)", btn, GUILayout.Height(34)))
            {
                levelSystem.AddScrap(Mathf.Max(1, Mathf.RoundToInt(levelSystem.Required * 0.2f)));
                game.Stats.fusionDiscarded++;
                Resume();
            }
            GUILayout.EndHorizontal();
            GUILayout.EndArea();
        }

        void DrawResult()
        {
            var s = game.Stats;
            var r = Center(480, 380);
            GUI.Box(r, "", box);
            GUILayout.BeginArea(new Rect(r.x + 24, r.y + 20, r.width - 48, r.height - 40));

            GUILayout.Label(victory ? "탈출 성공" : "폐기 처리됨", title);
            GUILayout.Space(10);
            int m = Mathf.FloorToInt(s.survivedSeconds / 60f), sec = Mathf.FloorToInt(s.survivedSeconds % 60f);
            GUILayout.Label($"생존 시간   {m}:{sec:00}", label);
            GUILayout.Label($"처치        {s.kills}", label);
            GUILayout.Label($"고철        {s.scrapCollected}", label);
            GUILayout.Label($"최대 무게   {s.maxWeight}", label);
            GUILayout.Label($"융합        {s.fusionCount}회" +
                            (s.fallbackCount > 0 ? $" (임시 규격 {s.fallbackCount})" : ""), label);
            GUILayout.Label($"부품 배출   {s.partsEjected}", label);
            GUILayout.Space(8);
            GUILayout.Label($"점수        {s.Score():N0}", new GUIStyle(label) { fontStyle = FontStyle.Bold });
            GUILayout.Label($"최고 기록   {SaveManager.BestScore:N0}", label);

            GUILayout.FlexibleSpace();
            if (GUILayout.Button("다시 시작", btn, GUILayout.Height(36))) game.Restart();
            GUILayout.EndArea();
        }

        Rect Center(float w, float h) =>
            new Rect(Screen.width / 2f - w / 2f, Screen.height / 2f - h / 2f, w, h);
    }
}
