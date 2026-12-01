using Coraline.Core;
using Coraline.OpenGLCore;
using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;

namespace Coraline.Rendering;

public sealed class PrimitiveSceneRenderer : IDisposable
{
    private ShaderProgram? _shader;
    private GpuMesh? _cubeMesh;
    private GpuMesh? _planeMesh;
    private GpuMesh? _cylinderMesh;
    private GpuMesh? _billboardMesh;
    private GpuMesh? _characterMesh;
    private Texture2D? _coralineTex, _coralineWalkTex, _beldamTex, _doorTex, _eyeTex;
    private readonly CharacterAnimator _animator = new();
    private float _lastElapsedTime;
    private bool _hasRendered, _disposed;

    public void Initialize()
    {
        _shader = ShaderLoader.Load("primitive_vertex.glsl", "primitive_fragment.glsl");
        _cubeMesh = new GpuMesh(PrimitiveMeshBuilder.CreateCube(1.0f));
        _planeMesh = new GpuMesh(PrimitiveMeshBuilder.CreatePlane(1.0f, 1.0f));
        _cylinderMesh = new GpuMesh(PrimitiveMeshBuilder.CreateCylinder(0.34f, 0.55f, 16));
        _billboardMesh = new GpuMesh(PrimitiveMeshBuilder.CreateBillboardQuad(2.4f, 1.8f));
        _characterMesh = new GpuMesh(PrimitiveMeshBuilder.CreateSubdividedQuad(2.4f, 1.8f, 16, 24));
        _coralineTex = TextureLoader.Load("coraline_player.jpg", exteriorCutoutTolerance: 0.14f);
        _coralineWalkTex = TextureLoader.Load("coraline_walk_sheet.png");
        _beldamTex = TextureLoader.Load("beldam_enemy.jpg", exteriorCutoutTolerance: 0.14f);
        _doorTex = TextureLoader.Load("small_door.jpg"); _eyeTex = TextureLoader.Load("ui_ghost_eye.jpg");
    }

    public void Render(RenderSnapshot snapshot, TacticalCamera3D camera, float aspectRatio, float elapsedTime = 0f)
    {
        if (_shader is null) return;

        var deltaTime = _hasRendered ? Math.Clamp(elapsedTime - _lastElapsedTime, 0f, 0.1f) : 0.016f;
        _lastElapsedTime = elapsedTime;
        _hasRendered = true;

        _shader.Use();
        _shader.SetMatrix4("uView", camera.GetViewMatrix());
        _shader.SetMatrix4("uProjection", camera.GetProjectionMatrix(aspectRatio));
        _shader.SetVector3("uLightDir", new Vector3(-0.45f, 0.85f, 0.35f));
        _shader.SetInt("uMainTex", 0);
        _shader.SetBool("uFlipX", false);
        _shader.SetVector4("uUvRect", new Vector4(0f, 0f, 1f, 1f));
        _shader.SetVector4("uCharAnim", Vector4.Zero);

        DrawTiles(snapshot);
        DrawEntities(snapshot, camera, elapsedTime, deltaTime);
        _shader.SetBool("uFlipX", false);
        _shader.SetVector4("uUvRect", new Vector4(0f, 0f, 1f, 1f));
        _shader.SetVector4("uCharAnim", Vector4.Zero);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _cubeMesh?.Dispose(); _planeMesh?.Dispose(); _cylinderMesh?.Dispose(); _billboardMesh?.Dispose(); _characterMesh?.Dispose();
        _coralineTex?.Dispose(); _coralineWalkTex?.Dispose(); _beldamTex?.Dispose(); _doorTex?.Dispose(); _eyeTex?.Dispose();
        _shader?.Dispose();
        _disposed = true;
    }

    private void DrawTiles(RenderSnapshot snapshot)
    {
        var isOther = snapshot.ActiveWorld == WorldDimension.OtherWorld;
        _shader!.SetBool("uUseTexture", false);
        _shader.SetFloat("uChromaTolerance", 0.0f);

        foreach (var tile in snapshot.Tiles)
        {
            var cx = tile.X + 0.5f;
            var cz = tile.Y + 0.5f;
            if (tile.IsWalkable)
                DrawMesh(_planeMesh!, Matrix4.CreateTranslation(cx, 0.0f, cz), GetFloorColor(tile, isOther));
            else
            {
                var wallH = tile.DiffersBetweenWorlds ? 1.15f : 1.55f;
                var wallCol = GetWallColor(tile, isOther);
                DrawMesh(_cubeMesh!, Matrix4.CreateScale(0.98f, wallH, 0.98f) * Matrix4.CreateTranslation(cx, wallH * 0.5f, cz), wallCol);
                DrawMesh(_cubeMesh!, Matrix4.CreateScale(1.02f, 0.12f, 1.02f) * Matrix4.CreateTranslation(cx, wallH + 0.06f, cz), new Vector4(wallCol.X * 0.72f, wallCol.Y * 0.72f, wallCol.Z * 0.78f, 1.0f));
            }
        }
    }

    private void DrawEntities(RenderSnapshot snapshot, TacticalCamera3D camera, float elapsedTime, float deltaTime)
    {
        var billboardYaw = MathF.Atan2(camera.Offset.X, camera.Offset.Z);
        var camRight = camera.Right;

        foreach (var entity in snapshot.Entities)
        {
            if (entity.VisibleIn != snapshot.ActiveWorld) continue;
            var pos = new Vector3(entity.Position.X, 0.02f, entity.Position.Y);
            if (entity.Type == EntityType.Player)
            {
                var pose = _animator.SamplePose(entity, camRight, elapsedTime, deltaTime);
                var walking = pose.StrideAmount >= 0.08f;
                DrawContactShadow(pos, 0.88f * pose.ShadowScale);
                DrawBillboard(pos, billboardYaw, 1.15f, walking ? _coralineWalkTex! : _coralineTex!, Vector4.One, 0.0f, pose,
                    walking ? new Vector4(pose.WalkFrame * 0.25f, 0f, 0.25f, 1f) : new Vector4(0f, 0f, 1f, 1f));
            }
            else if (entity.Type == EntityType.Guard)
            {
                var pose = _animator.SamplePose(entity, camRight, elapsedTime, deltaTime);
                var tint = entity.StateTag == "AlertChase" ? new Vector4(1.0f, 0.45f, 0.45f, 1.0f) : Vector4.One;
                DrawContactShadow(pos, 1.12f * pose.ShadowScale);
                DrawBillboard(pos, billboardYaw, 1.45f, _beldamTex!, tint, 0.0f, pose);
            }
            else if (entity.Type == EntityType.SmallDoor)
            {
                DrawBillboard(pos, billboardYaw, 1.20f, _doorTex!, Vector4.One, 0.09f);
            }
            else if (entity.Type == EntityType.GhostEye)
            {
                var bob = MathF.Sin(elapsedTime * 3.0f + entity.EntityId) * 0.08f;
                _shader!.SetBool("uUseTexture", false); _shader.SetBool("uFlipX", false);
                _shader.SetVector4("uCharAnim", Vector4.Zero); _shader.SetFloat("uChromaTolerance", 0.0f);
                DrawMesh(_cylinderMesh!, Matrix4.CreateTranslation(pos.X, 0.28f, pos.Z), new Vector4(0.35f, 0.40f, 0.52f, 1.0f));
                DrawBillboard(new Vector3(pos.X, 0.62f + bob, pos.Z), billboardYaw, 0.65f, _eyeTex!, Vector4.One, 0.10f);
            }
        }
    }

    private static Vector4 GetFloorColor(TileRenderState tile, bool isOther)
    {
        if (tile.DiffersBetweenWorlds) return new Vector4(0.24f, 0.78f, 0.82f, 1.0f);

        var checker = (tile.X + tile.Y) % 2 == 0;
        if (tile.X < 8)
        {
            var plank = tile.Y % 2 == 0;
            return isOther
                ? (plank ? new Vector4(0.14f, 0.13f, 0.26f, 1f) : new Vector4(0.11f, 0.10f, 0.22f, 1f))
                : (plank ? new Vector4(0.32f, 0.23f, 0.18f, 1f) : new Vector4(0.27f, 0.19f, 0.15f, 1f));
        }
        if (tile.X < 16)
        {
            return isOther
                ? (checker ? new Vector4(0.18f, 0.20f, 0.34f, 1f) : new Vector4(0.09f, 0.10f, 0.20f, 1f))
                : (checker ? new Vector4(0.38f, 0.37f, 0.34f, 1f) : new Vector4(0.20f, 0.20f, 0.22f, 1f));
        }
        if (tile.X is >= 18 and <= 21 && tile.Y is >= 4 and <= 11)
            return isOther ? new Vector4(0.26f, 0.15f, 0.36f, 1f) : new Vector4(0.42f, 0.18f, 0.22f, 1f);

        return isOther
            ? (checker ? new Vector4(0.13f, 0.14f, 0.25f, 1f) : new Vector4(0.10f, 0.12f, 0.21f, 1f))
            : (checker ? new Vector4(0.24f, 0.20f, 0.18f, 1f) : new Vector4(0.21f, 0.17f, 0.16f, 1f));
    }

    private static Vector4 GetWallColor(TileRenderState tile, bool isOther)
    {
        if (tile.DiffersBetweenWorlds) return new Vector4(0.62f, 0.24f, 0.38f, 1.0f);
        return isOther ? new Vector4(0.29f, 0.21f, 0.45f, 1.0f) : new Vector4(0.45f, 0.39f, 0.33f, 1.0f);
    }

    private void DrawContactShadow(Vector3 groundPos, float radiusScale)
    {
        GL.Enable(EnableCap.Blend);
        GL.BlendFunc(BlendingFactor.SrcAlpha, BlendingFactor.OneMinusSrcAlpha);
        _shader!.SetBool("uUseTexture", false); _shader.SetBool("uFlipX", false);
        _shader.SetVector4("uCharAnim", Vector4.Zero); _shader.SetFloat("uChromaTolerance", 0.0f);
        DrawMesh(_cylinderMesh!, Matrix4.CreateScale(radiusScale, 0.02f, radiusScale) * Matrix4.CreateTranslation(groundPos.X, 0.015f, groundPos.Z), new Vector4(0.03f, 0.03f, 0.05f, 0.45f));
        GL.Disable(EnableCap.Blend);
    }

    private void DrawBillboard(Vector3 position, float yaw, float scale, Texture2D texture, Vector4 tint, float chromaTolerance, CharacterAnimPose? pose = null, Vector4? uvRect = null)
    {
        var anim = pose ?? new CharacterAnimPose(0, 0f, 0f, false, 0f, false, 1f);
        texture.Bind(TextureUnit.Texture0);
        _shader!.SetBool("uUseTexture", true);
        _shader.SetBool("uFlipX", anim.FlipX);
        _shader.SetVector4("uUvRect", uvRect ?? new Vector4(0f, 0f, 1f, 1f));
        _shader.SetVector4("uCharAnim", pose.HasValue ? new Vector4(anim.WalkPhase, anim.StrideAmount, anim.IsBeldam ? 1f : 0f, anim.IdleTime) : Vector4.Zero);
        _shader.SetFloat("uChromaTolerance", chromaTolerance);
        DrawMesh(pose is { IsBeldam: true } ? _characterMesh! : _billboardMesh!, Matrix4.CreateScale(scale) * Matrix4.CreateRotationY(yaw) * Matrix4.CreateTranslation(position), tint);
    }

    private void DrawMesh(GpuMesh mesh, Matrix4 model, Vector4 baseColor)
    {
        _shader!.SetMatrix4("uModel", model);
        _shader.SetVector4("uBaseColor", baseColor);
        mesh.Draw();
    }
}
