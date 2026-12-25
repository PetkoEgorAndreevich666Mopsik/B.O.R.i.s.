using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace BORis
{
    public enum DirtProjection { XY, XZ, ZY }
    public enum DirtPatternMode { Procedural, FixedTexture, RandomTexture, Warehouse, Boris, Service }
    public enum DirtPatternChannel { Auto, Alpha, Luminance }

    public sealed class DirtPatch : MonoBehaviour
    {
        const int MinResolution = 64;
        static readonly int MaskId = Shader.PropertyToID("_DirtMask");
        static readonly int BoundsMinId = Shader.PropertyToID("_DirtBoundsMin");
        static readonly int BoundsSizeId = Shader.PropertyToID("_DirtBoundsSize");
        static readonly int ProjectionId = Shader.PropertyToID("_DirtProjection");
        static readonly int WorldToDirtId = Shader.PropertyToID("_DirtWorldToLocal");
        static readonly int SurfaceDirectionId = Shader.PropertyToID("_DirtSurfaceDirectionWS");
        static readonly int NormalThresholdId = Shader.PropertyToID("_DirtNormalThreshold");
        static readonly int MatteDustId = Shader.PropertyToID("_MatteDust");

        [Header("Gameplay")]
        [SerializeField, Tooltip("Название зоны в интерфейсе ремонта.")] string displayName = "Грязный участок";
        [SerializeField, Tooltip("Эту зону можно чистить только после снятия крышки.")] bool requiresOpenCover;

        [Header("Surface projection")]
        [SerializeField, Min(.001f)] float projectionDepth = .08f;
        [SerializeField, Tooltip("Материал шейдера BORis/RepairDirt.")] Material overlayMaterial;
        [SerializeField, Tooltip("Видимые меши, на геометрию которых проецируется грязь.")] MeshRenderer[] surfaceRenderers;
        [SerializeField, Tooltip("Плоскость проекции: XY для передней/задней стороны, ZY для боковины, XZ для верха/низа.")] DirtProjection projection;
        [SerializeField, Tooltip("Локальный поворот проектора. В плоскости XY рисунок вращает Z, в XZ — Y, в ZY — X; остальные углы наклоняют проектор на диагональную поверхность.")] Vector3 projectionRotation;
        [SerializeField, Tooltip("Локальное направление наружной нормали загрязнённой стороны.")] Vector3 surfaceDirection = Vector3.back;
        [SerializeField, Range(.1f, .99f), Tooltip("Насколько строго нормаль полигона должна смотреть в Surface Direction. Для округлых поверхностей ставьте 0.1–0.25, чтобы грязь и очистка не обрывались на изгибах.")] float normalThreshold = .72f;

        [Header("Mask shape (normalized 0..1)")]
        [SerializeField, Tooltip("Центр пятна внутри проекционной области.")] Vector2 maskCenter = new(.5f, .5f);
        [SerializeField, Tooltip("Ширина и высота пятна относительно проекционной области.")] Vector2 maskSize = new(.4f, .4f);
        [SerializeField, Tooltip("Основной цвет и прозрачность грязи.")] Color dirtColor = new(.44f, .31f, .16f, .9f);
        [SerializeField, Range(0f, .5f), Tooltip("Разброс светлых и тёмных точек внутри пятна.")] float colorVariation = .25f;
        [SerializeField, Range(0f, .3f), Tooltip("Неровность края пятна.")] float edgeNoise = .16f;
        [SerializeField, Range(64, 512), Tooltip("Разрешение runtime-маски. 256 обычно достаточно.")] int maskResolution = 256;

        [Header("Pattern source")]
        [SerializeField, Tooltip("Procedural создаёт случайное органическое пятно; FixedTexture берёт выбранную текстуру; RandomTexture случайно выбирает одну из списка.")] DirtPatternMode patternMode;
        [SerializeField, Tooltip("Набор чёрно-белых или прозрачных масок грязи.")] Texture2D[] dirtPatterns;
        [SerializeField, Min(0), Tooltip("Индекс текстуры для режима FixedTexture.")] int fixedPatternIndex;
        [SerializeField, Tooltip("Auto использует Alpha, если в нём есть прозрачность, иначе яркость изображения.")] DirtPatternChannel patternChannel;
        [SerializeField, Tooltip("Инвертировать выбранный канал маски.")] bool invertPattern;
        [SerializeField, Tooltip("0 — новый случайный вариант при каждом создании; другое число делает выбор воспроизводимым.")] int patternSeed;

        readonly List<GameObject> overlayObjects = new();
        Texture2D mask;
        Material material;
        Color32[] pixels;
        byte[] depositedOpacity;
        Bounds localBounds;
        Matrix4x4 projectorToWorld;
        Matrix4x4 worldToProjector;
        Vector2 surfaceWorldSize;
        int runtimeResolution;
        int initialDirty, remainingDirty;
        WarehouseDust.Surface deposit = WarehouseDust.Surface.None;
        internal event System.Action<Vector3, Vector3> Brushed;
        internal WarehouseDust.Surface Deposit => deposit;

        public string DisplayName => displayName;
        public bool RequiresOpenCover => requiresOpenCover;
        public float Cleanliness => initialDirty == 0 ? 1f : 1f - (float)remainingDirty / initialDirty;
        public bool IsClean => Cleanliness >= (deposit == WarehouseDust.Surface.None ? .9f : .95f);
        public Texture2D Mask => mask;
        internal void GuidePulse(bool visible)
        {
            if (material != null) material.SetFloat("_GuidePulse", visible ? 1f : 0f);
        }
        public Texture2D ActivePattern { get; private set; }

        // Configure a runtime surface while its GameObject is still inactive.
        internal void Configure(string label, int seed, Vector2 size, int resolution,
            MeshRenderer surface = null, bool inside = false)
        {
            displayName = label;
            patternSeed = seed;
            maskSize = size;
            maskResolution = resolution;
            if (surface != null) surfaceRenderers = new[] { surface };
            requiresOpenCover = inside;
        }

        // Also supports runtime projectors created before an order is assigned.
        public void ConfigureWarehouseDust()
        {
            if (deposit != WarehouseDust.Surface.None) return;
            deposit = WarehouseDust.ForSurface(name);
            if (mask == null || deposit == WarehouseDust.Surface.None) return;
            PaintWarehouseDust();
            mask.SetPixels32(pixels);
            mask.Apply(false);
            if (material != null) material.SetFloat(MatteDustId, 1);
        }

        void Awake()
        {
            surfaceDirection = surfaceDirection.sqrMagnitude > .0001f ? surfaceDirection.normalized : Vector3.back;
            localBounds = GetProjectionBounds();
            if (patternMode is DirtPatternMode.Warehouse or DirtPatternMode.Boris or DirtPatternMode.Service)
                ConfigureWarehouseDust();
            BuildMask();
            BuildOverlayMaterial();
            BuildSurfaceOverlays();
            RefreshProjection();
        }

        Bounds GetProjectionBounds()
        {
            if (TryGetComponent(out BoxCollider box)) return new Bounds(box.center, box.size);
            if (TryGetComponent(out MeshFilter filter) && filter.sharedMesh != null) return filter.sharedMesh.bounds;
            return new Bounds(Vector3.zero, Vector3.one);
        }

        Bounds CenteredProjectionBounds
        {
            get
            {
                Vector3 size = localBounds.size;
                int depthAxis = projection == DirtProjection.XY ? 2 : projection == DirtProjection.XZ ? 1 : 0;
                size[depthAxis] = Mathf.Max(size[depthAxis], projectionDepth);
                return new Bounds(Vector3.zero, size);
            }
        }

        public bool ContainsSurfacePoint(Vector3 worldPoint) =>
            CenteredProjectionBounds.Contains(GetProjectorLocalToWorld().inverse.MultiplyPoint3x4(worldPoint));

        Matrix4x4 GetProjectorLocalToWorld() => transform.localToWorldMatrix
            * Matrix4x4.TRS(localBounds.center, Quaternion.Euler(projectionRotation), Vector3.one);

        Vector3 GetProjectorNormalWorld()
        {
            Matrix4x4 projector = GetProjectorLocalToWorld();
            return projector.inverse.transpose.MultiplyVector(surfaceDirection).normalized;
        }

        void BuildMask()
        {
            runtimeResolution = Mathf.Clamp(Mathf.ClosestPowerOfTwo(maskResolution), MinResolution, 512);
            pixels = new Color32[runtimeResolution * runtimeResolution];
            if (deposit != WarehouseDust.Surface.None) PaintWarehouseDust();
            else PaintDefaultMask();

            mask = new Texture2D(runtimeResolution, runtimeResolution, TextureFormat.RGBA32, false)
            {
                name = name + " Dirt Mask",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            mask.SetPixels32(pixels);
            mask.Apply(false);
        }

        void PaintWarehouseDust()
        {
            ActivePattern = null;
            WarehouseDust.Paint(deposit, runtimeResolution, pixels, patternMode);
            // Weight the goal by visible opacity. A faint halo should never
            // cost as much progress as sand packed into a seam.
            initialDirty = 0;
            depositedOpacity = new byte[pixels.Length];
            for (int i = 0; i < pixels.Length; ++i)
            {
                depositedOpacity[i] = pixels[i].a;
                initialDirty += pixels[i].a;
            }
            remainingDirty = initialDirty;
        }

        void PaintDefaultMask()
        {
            int seed = patternSeed != 0 ? patternSeed : System.Guid.NewGuid().GetHashCode();
            var random = new System.Random(seed);
            Texture2D selectedPattern = SelectPattern(random);
            ActivePattern = selectedPattern;
            Texture2D readablePattern = selectedPattern != null ? CreateReadablePattern(selectedPattern) : null;
            DirtPatternChannel resolvedChannel = ResolvePatternChannel(readablePattern);
            CreateProceduralBlobs(random, readablePattern == null, out Vector2[] blobCenters, out Vector2[] blobRadii);
            Vector2 halfSize = new(Mathf.Max(.001f, maskSize.x * .5f), Mathf.Max(.001f, maskSize.y * .5f));
            for (int y = 0; y < runtimeResolution; y++)
                for (int x = 0; x < runtimeResolution; x++)
                {
                    Vector2 uv = new((x + .5f) / runtimeResolution, (y + .5f) / runtimeResolution);
                    Vector2 normalized = new((uv.x - maskCenter.x) / halfSize.x, (uv.y - maskCenter.y) / halfSize.y);
                    int grain = PositiveModulo(x * 37 + y * 71 + x * y * 13 + seed, 29);
                    float grainSigned = grain / 28f * 2f - 1f;
                    float coverage = readablePattern != null
                        ? SamplePattern(readablePattern, resolvedChannel, normalized)
                        : SampleProceduralPattern(normalized, grainSigned, blobCenters, blobRadii);
                    float brightness = 1f + grainSigned * colorVariation;
                    Color sample = new(
                        Mathf.Clamp01(dirtColor.r * brightness),
                        Mathf.Clamp01(dirtColor.g * brightness),
                        Mathf.Clamp01(dirtColor.b * brightness),
                        dirtColor.a * coverage);
                    pixels[y * runtimeResolution + x] = sample;
                    if (sample.a > 1f / 255f) initialDirty++;
                }

            if (readablePattern != null) Destroy(readablePattern);
            remainingDirty = initialDirty;
        }

        Texture2D SelectPattern(System.Random random)
        {
            if (patternMode == DirtPatternMode.Procedural || dirtPatterns == null || dirtPatterns.Length == 0) return null;
            var valid = new List<Texture2D>();
            foreach (Texture2D pattern in dirtPatterns)
                if (pattern != null) valid.Add(pattern);
            if (valid.Count == 0) return null;
            if (patternMode == DirtPatternMode.RandomTexture) return valid[random.Next(valid.Count)];
            return dirtPatterns[Mathf.Clamp(fixedPatternIndex, 0, dirtPatterns.Length - 1)]
                ?? valid[0];
        }

        Texture2D CreateReadablePattern(Texture2D source)
        {
            RenderTexture temporary = RenderTexture.GetTemporary(runtimeResolution, runtimeResolution, 0,
                RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
            RenderTexture previous = RenderTexture.active;
            Graphics.Blit(source, temporary);
            RenderTexture.active = temporary;
            var readable = new Texture2D(runtimeResolution, runtimeResolution, TextureFormat.RGBA32, false, true)
            {
                name = source.name + " Runtime Copy",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            readable.ReadPixels(new Rect(0, 0, runtimeResolution, runtimeResolution), 0, 0, false);
            readable.Apply(false, false);
            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(temporary);
            return readable;
        }

        DirtPatternChannel ResolvePatternChannel(Texture2D pattern)
        {
            if (pattern == null || patternChannel != DirtPatternChannel.Auto) return patternChannel;
            Color32[] samples = pattern.GetPixels32();
            for (int i = 0; i < samples.Length; i += Mathf.Max(1, samples.Length / 256))
                if (samples[i].a < 250) return DirtPatternChannel.Alpha;
            return DirtPatternChannel.Luminance;
        }

        float SamplePattern(Texture2D pattern, DirtPatternChannel channel, Vector2 normalized)
        {
            Vector2 patternUV = normalized * .5f + Vector2.one * .5f;
            if (patternUV.x < 0f || patternUV.x > 1f || patternUV.y < 0f || patternUV.y > 1f) return 0f;
            Color sample = pattern.GetPixelBilinear(patternUV.x, patternUV.y);
            float coverage = channel == DirtPatternChannel.Luminance ? sample.grayscale : sample.a;
            return invertPattern ? 1f - coverage : coverage;
        }

        static int PositiveModulo(int value, int divisor) => (value % divisor + divisor) % divisor;

        static void CreateProceduralBlobs(System.Random random, bool create, out Vector2[] centers, out Vector2[] radii)
        {
            if (!create)
            {
                centers = null;
                radii = null;
                return;
            }

            int count = random.Next(4, 8);
            centers = new Vector2[count];
            radii = new Vector2[count];
            centers[0] = new Vector2(RandomRange(random, -.12f, .12f), RandomRange(random, -.12f, .12f));
            radii[0] = new Vector2(RandomRange(random, .62f, .92f), RandomRange(random, .55f, .88f));
            for (int i = 1; i < count; i++)
            {
                centers[i] = new Vector2(RandomRange(random, -.62f, .62f), RandomRange(random, -.62f, .62f));
                radii[i] = new Vector2(RandomRange(random, .24f, .58f), RandomRange(random, .2f, .52f));
            }
        }

        float SampleProceduralPattern(Vector2 point, float grainSigned, Vector2[] centers, Vector2[] radii)
        {
            float field = float.NegativeInfinity;
            for (int i = 0; i < centers.Length; i++)
            {
                Vector2 distance = point - centers[i];
                Vector2 normalized = new(distance.x / radii[i].x, distance.y / radii[i].y);
                field = Mathf.Max(field, 1f - normalized.sqrMagnitude);
            }
            return field + grainSigned * edgeNoise >= 0f ? 1f : 0f;
        }

        static float RandomRange(System.Random random, float minimum, float maximum) =>
            Mathf.Lerp(minimum, maximum, (float)random.NextDouble());

        void BuildOverlayMaterial()
        {
            if (overlayMaterial != null)
            {
                material = new Material(overlayMaterial);
            }
            else
            {
                Shader shader = Shader.Find("BORis/RepairDirt");
                if (shader != null) material = new Material(shader);
            }

            if (material == null)
            {
                Debug.LogError($"{name}: RepairDirt material is missing", this);
                enabled = false;
                return;
            }

            material.name = name + " Dirt Overlay";
            material.SetTexture(MaskId, mask);
            Bounds projectorBounds = CenteredProjectionBounds;
            material.SetVector(BoundsMinId, projectorBounds.min);
            material.SetVector(BoundsSizeId, projectorBounds.size);
            material.SetFloat(ProjectionId, (float)projection);
            material.SetFloat(NormalThresholdId, normalThreshold);
            material.SetFloat(MatteDustId, deposit == WarehouseDust.Surface.None ? 0 : 1);
            if (patternMode == DirtPatternMode.Warehouse && deposit == WarehouseDust.Surface.Panel)
            {
                // The panel is the first square in the vertically stacked atlas.
                var atlas = Resources.Load<Texture2D>("MiraDust");
                material.SetTexture("_EnamelFilm", atlas);
                material.SetTextureScale("_EnamelFilm", new Vector2(1, (float)WarehouseDust.Size / atlas.height));
                material.SetFloat("_FilmStrength", .12f);
            }
        }

        void BuildSurfaceOverlays()
        {
            if (material == null) return;
            if (surfaceRenderers == null || surfaceRenderers.Length == 0)
            {
                MeshRenderer ownRenderer = GetComponent<MeshRenderer>();
                surfaceRenderers = ownRenderer != null ? new[] { ownRenderer } : System.Array.Empty<MeshRenderer>();
            }

            foreach (MeshRenderer source in surfaceRenderers) AddSurfaceOverlay(source);

            if (overlayObjects.Count == 0)
            {
                Debug.LogError($"{name}: DirtPatch has no valid surface renderers", this);
                enabled = false;
            }
        }

        // A fastener and its cover share one projector and one mutable mask.
        internal MeshRenderer AddSurfaceOverlay(MeshRenderer source)
        {
            if (!source || !material || !source.TryGetComponent(out MeshFilter filter) || !filter.sharedMesh) return null;
            var overlay = new GameObject(name + " Dirt Surface")
            {
                layer = source.gameObject.layer,
                hideFlags = HideFlags.DontSave
            };
            overlay.transform.SetParent(source.transform, false);
            overlay.AddComponent<MeshFilter>().sharedMesh = filter.sharedMesh;
            var renderer = overlay.AddComponent<MeshRenderer>();
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            var materials = new Material[Mathf.Max(1, filter.sharedMesh.subMeshCount)];
            System.Array.Fill(materials, material);
            renderer.sharedMaterials = materials;
            overlayObjects.Add(overlay);
            return renderer;
        }

        void LateUpdate() => RefreshProjection();

        void RefreshProjection()
        {
            if (material == null) return;
            projectorToWorld = GetProjectorLocalToWorld();
            worldToProjector = projectorToWorld.inverse;
            material.SetMatrix(WorldToDirtId, worldToProjector);
            material.SetVector(SurfaceDirectionId, GetProjectorNormalWorld());

            Vector3 xAxis = projectorToWorld.MultiplyVector(Vector3.right * localBounds.size.x);
            Vector3 yAxis = projectorToWorld.MultiplyVector(Vector3.up * localBounds.size.y);
            Vector3 zAxis = projectorToWorld.MultiplyVector(Vector3.forward * localBounds.size.z);
            surfaceWorldSize = projection switch
            {
                DirtProjection.XZ => new Vector2(xAxis.magnitude, zAxis.magnitude),
                DirtProjection.ZY => new Vector2(zAxis.magnitude, yAxis.magnitude),
                _ => new Vector2(xAxis.magnitude, yAxis.magnitude)
            };
        }

        public bool AcceptsContact(Vector3 worldNormal) =>
            Vector3.Dot(GetProjectorNormalWorld(), worldNormal.normalized) >= normalThreshold;

        public bool MatchesSurfaceHit(RaycastHit hit)
        {
            if (!isActiveAndEnabled || surfaceRenderers == null || hit.collider == null
                || !ContainsSurfacePoint(hit.point) || !AcceptsContact(hit.normal)) return false;
            var part = hit.collider.GetComponentInParent<RepairPart>();
            var robot = hit.collider.GetComponentInParent<RobotRepair>();
            foreach (var source in surfaceRenderers)
                if (source != null && source.GetComponentInParent<RepairPart>() == part
                    && (part != null || hit.collider.transform.IsChildOf(source.transform)
                        || robot != null && source.GetComponentInParent<RobotRepair>() == robot)) return true;
            return false;
        }

        public int CleanStroke(Vector3 worldFrom, Vector3 worldTo, float radius)
        {
            if (!ContainsSurfacePoint(worldFrom) || !ContainsSurfacePoint(worldTo)) return 0;
            RefreshProjection();
            int cleaned = FinishStroke(RasterStroke(WorldToMask(worldFrom), WorldToMask(worldTo), radius));
            if (cleaned > 0) Brushed?.Invoke(worldFrom, worldTo);
            return cleaned;
        }

        internal float Sweep(Vector3 worldFrom, Vector3 worldTo, Vector3 previousAxis, Vector3 axis,
            float turnDistance, float halfWidth, float halfDepth)
        {
            if (IsClean || worldFrom == worldTo || !ContainsSurfacePoint(worldFrom) || !ContainsSurfacePoint(worldTo)) return 0;
            RefreshProjection();
            Vector2 from = WorldToMask(worldFrom), to = WorldToMask(worldTo);
            // On abrupt turns a single sample can swing a corner through
            // several centimetres. Trace the same arc as the turning wrist,
            // but upload the mask and notify the paper corner only once.
            int steps = Mathf.Max(1, Mathf.CeilToInt(Vector3.Angle(previousAxis, axis) / 3f));
            float travel = Vector3.Distance(worldFrom, worldTo) / turnDistance;
            float turn = 1 - Mathf.Exp(-travel);
            int before = remainingDirty;
            int cleaned = 0;
            Vector2 a = from;
            for (int i = 1; i <= steps; ++i)
            {
                float t = i == steps ? 1 : -Mathf.Log(1 - turn * i / steps) / travel;
                Vector2 b = Vector2.Lerp(from, to, t);
                Vector3 tangent = Vector3.Slerp(previousAxis, axis, (i - .5f) / steps);
                Vector2 facing = Vector2.Scale(WorldToMask(worldFrom + tangent) - from, surfaceWorldSize).normalized;
                cleaned += RasterStroke(a, b, halfWidth, halfDepth, facing);
                a = b;
            }
            // Measure the displaced layer before the final cleanliness threshold
            // clears the last traces. A partial tuft pass only lifts its share.
            float removed = (before - remainingDirty) * (surfaceWorldSize.x * surfaceWorldSize.y / pixels.Length);
            if (deposit != WarehouseDust.Surface.None) removed /= 255f;
            FinishStroke(cleaned);
            if (cleaned > 0) Brushed?.Invoke(worldFrom, worldTo);
            return removed;
        }

        internal void RestoreClean()
        {
            System.Array.Clear(pixels, 0, pixels.Length);
            remainingDirty = 0;
            mask.SetPixels32(pixels);
            mask.Apply(false);
        }

        // A discrete deposit (individual grains or leaves) has exactly two
        // states per cell. Save its occupancy, not the procedural colours or
        // the rendered texture. Continuous dust still uses its own opacity.
        internal string CaptureGrains()
        {
            if (remainingDirty == initialDirty) return "";
            var occupied = new byte[pixels.Length / 8];
            for (int i = 0; i < pixels.Length; i++)
                if (pixels[i].a != 0) occupied[i >> 3] |= (byte)(1 << (i & 7));
            return System.Convert.ToBase64String(occupied);
        }

        internal void PlaceGrains(Color32[] grains, string saved)
        {
            var occupied = new byte[pixels.Length / 8];
            bool restore = !string.IsNullOrEmpty(saved)
                && System.Convert.TryFromBase64String(saved, occupied, out int bytes) && bytes == occupied.Length;
            initialDirty = remainingDirty = 0;
            for (int i = 0; i < pixels.Length; i++)
            {
                pixels[i] = grains[i];
                if (grains[i].a == 0) continue;
                initialDirty++;
                if (restore && (occupied[i >> 3] & (1 << (i & 7))) == 0) pixels[i].a = 0;
                else remainingDirty++;
            }
            mask.filterMode = FilterMode.Point;
            mask.SetPixels32(pixels);
            mask.Apply(false);
            if (material != null)
            {
                material.SetFloat(NormalThresholdId, .05f);
                material.SetFloat(MatteDustId, 1f);
            }
        }

        // Kept for save/progress helpers that intentionally clean a normalized mask in one stroke.
        public int CleanStroke(Vector2 from, Vector2 to, float radius)
        {
            RefreshProjection();
            return FinishStroke(RasterStroke(from, to, radius));
        }

        int RasterStroke(Vector2 from, Vector2 to, float radius, float halfDepth = 0, Vector2 facing = default)
        {
            if (!isActiveAndEnabled || !ValidUV(from) || !ValidUV(to) || !float.IsFinite(radius) || radius <= 0f) return 0;
            if (surfaceWorldSize.x <= 0f || surfaceWorldSize.y <= 0f) return 0;

            Vector2 start = Vector2.Scale(from, surfaceWorldSize);
            Vector2 segment = Vector2.Scale(to, surfaceWorldSize) - start;
            // At 800 fps even a brisk 38 cm/s swipe advances less than 0.5 mm.
            // Keep a small floor for sensor jitter when the pointer rests.
            float minStep = halfDepth == 0 && deposit == WarehouseDust.Surface.None ? .0005f : .00001f;
            if (segment.sqrMagnitude < minStep * minStep) return 0;
            float length = segment.magnitude;
            Vector2 direction = segment / length;
            if (facing == Vector2.zero) facing = direction;
            if (Vector2.Dot(facing, segment) < 0) facing = -facing;
            Vector2 side = Vector2.Perpendicular(facing);
            float forwardTravel = Vector2.Dot(segment, facing);
            float sidewaysTravel = Vector2.Dot(segment, side);
            // A fast pass sweeps the entire edge between samples. Only the
            // bristle depth may extend past the start or end of a short flick.
            Vector2 margin = halfDepth > 0 ? new Vector2(
                Mathf.Abs(side.x) * radius + Mathf.Abs(facing.x) * halfDepth,
                Mathf.Abs(side.y) * radius + Mathf.Abs(facing.y) * halfDepth) : Vector2.one * radius;
            int minX = Mathf.Max(0, Mathf.FloorToInt((Mathf.Min(from.x, to.x) - margin.x / surfaceWorldSize.x) * runtimeResolution));
            int maxX = Mathf.Min(runtimeResolution - 1, Mathf.CeilToInt((Mathf.Max(from.x, to.x) + margin.x / surfaceWorldSize.x) * runtimeResolution));
            int minY = Mathf.Max(0, Mathf.FloorToInt((Mathf.Min(from.y, to.y) - margin.y / surfaceWorldSize.y) * runtimeResolution));
            int maxY = Mathf.Min(runtimeResolution - 1, Mathf.CeilToInt((Mathf.Max(from.y, to.y) + margin.y / surfaceWorldSize.y) * runtimeResolution));
            if (halfDepth > 0)
            {
                // Keep the full footprint as the broad phase, but move the
                // active tufts to the leading end on a lengthwise stroke.
                float working = BrushTool.WorkingHalfWidth(radius, halfDepth, sidewaysTravel / length);
                start += side * (Mathf.Sign(sidewaysTravel) * (radius - working));
                radius = working;
            }
            int cleaned = 0;
            for (int y = minY; y <= maxY; y++)
                for (int x = minX; x <= maxX; x++)
                {
                    int index = y * runtimeResolution + x;
                    if (pixels[index].a == 0) continue;
                    Vector2 cell = Vector2.Scale(new Vector2((x + .5f) / runtimeResolution, (y + .5f) / runtimeResolution), surfaceWorldSize);
                    float along = Vector2.Dot(cell - start, facing);
                    byte residue = 0;
                    if (halfDepth > 0)
                    {
                        if (along < -halfDepth || along > forwardTravel + halfDepth) continue;
                        // During a turn the edge can also slide lengthwise.
                        // Find the closest tuft while the cell is under the edge.
                        float begin = forwardTravel > 0 ? Mathf.Max(0, (along - halfDepth) / forwardTravel) : 0;
                        float end = forwardTravel > 0 ? Mathf.Min(1, (along + halfDepth) / forwardTravel) : 1;
                        float across = Vector2.Dot(cell - start, side);
                        float nearest = sidewaysTravel == 0 ? 0 : Mathf.Clamp(across / sidewaysTravel, begin, end);
                        float offset = across - sidewaysTravel * nearest;
                        if (Mathf.Abs(offset) > radius) continue;
                        if (depositedOpacity != null)
                        {
                            float tip = Mathf.Max(-along, along - forwardTravel) / halfDepth;
                            residue = TuftResidue(depositedOpacity[index], offset / radius, tip);
                            if (residue >= pixels[index].a) continue;
                        }
                    }
                    else if ((cell - start - direction * Mathf.Clamp(along, 0, length)).sqrMagnitude > radius * radius)
                        continue;
                    remainingDirty -= deposit == WarehouseDust.Surface.None ? 1 : pixels[index].a - residue;
                    pixels[index].a = residue;
                    cleaned++;
                }
            return cleaned;
        }

        int FinishStroke(int cleaned)
        {
            if (cleaned == 0) return 0;
            if (IsClean)
            {
                RestoreClean();
                return cleaned;
            }
            mask.SetPixels32(pixels);
            mask.Apply(false);
            return cleaned;
        }

        // Between bundles the tips exert less pressure. A return pass
        // lays those strands the other way and collects the faint lines.
        // Use the original opacity so extra frames never scrub in place.
        static byte TuftResidue(byte original, float across, float tip)
        {
            float wave = Mathf.Sin(across * 73f);
            float gap = Mathf.Max(0, Mathf.Sin(across * 38f + .54f * wave) - .64f);
            float edge = Mathf.InverseLerp(.84f, 1, Mathf.Abs(across));
            float end = Mathf.InverseLerp(.12f + .18f * wave, 1, tip);
            float trace = Mathf.Abs(across) < .12f ? 0 : gap * gap * 1.53f;
            float residual = Mathf.Max(trace, Mathf.Max(.88f * edge * edge, .82f * end * end));
            return (byte)(original * residual);
        }

        Vector2 WorldToMask(Vector3 worldPoint)
        {
            Vector3 local = worldToProjector.MultiplyPoint3x4(worldPoint);
            Bounds projectorBounds = CenteredProjectionBounds;
            Vector3 size = projectorBounds.size;
            Vector3 offset = local - projectorBounds.min;
            return projection switch
            {
                DirtProjection.XZ => new Vector2(offset.x / size.x, offset.z / size.z),
                DirtProjection.ZY => new Vector2(offset.z / size.z, offset.y / size.y),
                _ => new Vector2(offset.x / size.x, offset.y / size.y)
            };
        }

        static bool ValidUV(Vector2 uv) => float.IsFinite(uv.x) && float.IsFinite(uv.y)
            && uv.x >= 0f && uv.x <= 1f && uv.y >= 0f && uv.y <= 1f;

        void OnValidate()
        {
            maskCenter = new Vector2(Mathf.Clamp01(maskCenter.x), Mathf.Clamp01(maskCenter.y));
            maskSize = new Vector2(Mathf.Clamp(maskSize.x, .001f, 2f), Mathf.Clamp(maskSize.y, .001f, 2f));
            maskResolution = Mathf.Clamp(Mathf.ClosestPowerOfTwo(maskResolution), MinResolution, 512);
            surfaceDirection = surfaceDirection.sqrMagnitude > .0001f ? surfaceDirection.normalized : Vector3.back;
        }

        void OnDrawGizmosSelected()
        {
            Bounds sourceBounds = GetProjectionBounds();
            Bounds bounds = new(Vector3.zero, sourceBounds.size);
            Vector3 center;
            Vector3 size;
            switch (projection)
            {
                case DirtProjection.XZ:
                    center = new Vector3(
                        bounds.min.x + bounds.size.x * maskCenter.x,
                        surfaceDirection.y >= 0f ? bounds.max.y : bounds.min.y,
                        bounds.min.z + bounds.size.z * maskCenter.y);
                    size = new Vector3(bounds.size.x * maskSize.x, Mathf.Max(bounds.size.y * .03f, .005f), bounds.size.z * maskSize.y);
                    break;
                case DirtProjection.ZY:
                    center = new Vector3(
                        surfaceDirection.x >= 0f ? bounds.max.x : bounds.min.x,
                        bounds.min.y + bounds.size.y * maskCenter.y,
                        bounds.min.z + bounds.size.z * maskCenter.x);
                    size = new Vector3(Mathf.Max(bounds.size.x * .03f, .005f), bounds.size.y * maskSize.y, bounds.size.z * maskSize.x);
                    break;
                default:
                    center = new Vector3(
                        bounds.min.x + bounds.size.x * maskCenter.x,
                        bounds.min.y + bounds.size.y * maskCenter.y,
                        surfaceDirection.z >= 0f ? bounds.max.z : bounds.min.z);
                    size = new Vector3(bounds.size.x * maskSize.x, bounds.size.y * maskSize.y, Mathf.Max(bounds.size.z * .03f, .005f));
                    break;
            }

            Matrix4x4 previous = Gizmos.matrix;
            Gizmos.matrix = transform.localToWorldMatrix
                * Matrix4x4.TRS(sourceBounds.center, Quaternion.Euler(projectionRotation), Vector3.one);
            Gizmos.color = new Color(1f, .75f, .1f, .9f);
            Gizmos.DrawWireCube(center, size);
            Gizmos.DrawRay(center, surfaceDirection * Mathf.Max(bounds.size.x, bounds.size.y, bounds.size.z) * .35f);
            Gizmos.matrix = previous;
        }

        void OnDestroy()
        {
            foreach (GameObject overlay in overlayObjects)
                if (overlay != null) Destroy(overlay);
            if (material != null) Destroy(material);
            if (mask != null) Destroy(mask);
        }
    }
}
