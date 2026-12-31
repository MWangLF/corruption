using System;
using System.Collections.Generic;
using System.Numerics;
using Corruption.Core;
using Dalamud.Hooking;
using FFXIVClientStructs.FFXIV.Client.Game.Object;
using FFXIVClientStructs.FFXIV.Client.Graphics.Scene;
using FFXIVClientStructs.Havok.Animation.Rig;
using FFXIVClientStructs.Havok.Common.Base.Math.QsTransform;

namespace Corruption.Game;

/// Draws a pregnant belly by moving and growing the body's belly bone each frame, after the game has posed the
/// character and before it is drawn: the place Customize+ and Slappy & Grabby change bones, and the method is Slappy's
/// (GPL-3.0). Nothing is saved to the character; with the hook off the body is as it was on the next frame.
///
/// The hook is only on while there is a belly to draw, and everything it touches is checked on every frame, since an
/// error in here takes the game down. The game's own part always runs.
public sealed unsafe class BellyPose : IDisposable
{
    /// The game's render call, after animation has posed the characters.
    private const string RenderSignature = "E8 ?? ?? ?? ?? 48 81 C3 ?? ?? ?? ?? BF ?? ?? ?? ?? 33 ED";

    private delegate nint RenderDelegate(nint a1, nint a2, nint a3, int a4);

    /// A character to draw a belly on: where it is in the object table, who it must still be, and how big, 0 to 1 and a
    /// little over.
    public readonly record struct Target(int ObjectIndex, uint EntityId, float Amount);

    /// What a skeleton has to work with, found once by name. Rest turns are in the model's space.
    private sealed class BoneSet
    {
        public int Hips = -1;
        public Quaternion HipsRest = Quaternion.Identity;
        public readonly List<(int Index, Quaternion RestTurn)> Belly = [];
        public int Spine = -1;
        public Quaternion SpineRest = Quaternion.Identity;
        public Vector3 SpineUp = Vector3.UnitY;
    }

    private readonly Dictionary<nint, BoneSet> boneSets = [];

    /// What was last written to a bone and what it was before, so a frame the game didn't pose again isn't grown twice.
    private readonly Dictionary<(nint Pose, int Bone), (hkQsTransformf Base, hkQsTransformf Result)> written = [];

    private Hook<RenderDelegate>? hook;
    private bool hookFailed;
    private Target[] targets = [];
    private bool loggedError;

    public BellyShape Shape { get; set; } = BellyShape.Default;

    /// How much of the belly is drawn by widening the lower spine, which clothes follow, and not by the belly bone,
    /// which most clothes don't. From 0, all belly bone, to 1. A body with no belly bone is all spine whatever this says.
    public float ClothesShare { get; set; }

    /// Why no belly can be drawn, or null.
    public string? Problem { get; private set; }

    /// Which bones the last belly drawn on the local character used, for Settings and the Debug page.
    public string LastUsed { get; private set; } = "nothing yet";

    public bool IsOn => hook is { IsEnabled: true };

    /// The bellies to draw from now on. An empty list switches the hook off. Framework thread.
    public void Set(IReadOnlyList<Target> wanted)
    {
        var list = new List<Target>();
        foreach (var t in wanted)
            if (t.Amount > 0.001f && float.IsFinite(t.Amount)) list.Add(t with { Amount = Math.Min(t.Amount, 4f) });
        targets = [.. list];
        if (targets.Length == 0)
        {
            if (hook is { IsEnabled: true }) hook.Disable();
            written.Clear();
            return;
        }
        if (hook is null && !hookFailed) Install();
        if (hook is { IsEnabled: false }) hook.Enable();
    }

    private void Install()
    {
        try
        {
            var address = Plugin.SigScanner.ScanText(RenderSignature);
            hook = Plugin.GameInterop.HookFromAddress<RenderDelegate>(address, OnRender);
        }
        catch (Exception e)
        {
            hookFailed = true;
            Problem = "Couldn't hook the game's bone update, so no belly can be drawn. A game update may have moved it.";
            Plugin.Log.Warning(e, "Belly growth: the render hook couldn't be installed.");
        }
    }

    private nint OnRender(nint a1, nint a2, nint a3, int a4)
    {
        try
        {
            foreach (var target in targets) Draw(target);
        }
        catch (Exception e)
        {
            if (!loggedError)
            {
                loggedError = true;
                Plugin.Log.Error(e, "Belly growth: drawing a belly failed. It's off until the plugin reloads.");
            }
            targets = [];
        }
        return hook!.Original(a1, a2, a3, a4);
    }

    private void Draw(Target target)
    {
        var manager = GameObjectManager.Instance();
        if (manager == null || target.ObjectIndex < 0 || target.ObjectIndex >= manager->Objects.IndexSorted.Length) return;
        var obj = manager->Objects.IndexSorted[target.ObjectIndex].Value;
        if (obj == null || obj->EntityId != target.EntityId || obj->DrawObject == null) return;
        if (obj->DrawObject->GetObjectType() != FFXIVClientStructs.FFXIV.Client.Graphics.Scene.ObjectType.CharacterBase) return;
        var body = (CharacterBase*)obj->DrawObject;
        if (body->GetModelType() != CharacterBase.ModelType.Human) return;
        var skeleton = body->Skeleton;
        if (skeleton == null || skeleton->PartialSkeletons == null) return;

        for (var p = 0; p < skeleton->PartialSkeletonCount; p++)
        {
            var pose = skeleton->PartialSkeletons[p].GetHavokPose(0);
            if (pose == null || pose->Skeleton == null) continue;
            var bones = BonesOf(pose->Skeleton);
            if (bones.Hips < 0) continue;
            var used = DrawOn(pose, bones, target.Amount);
            if (used is not null && target.ObjectIndex == 0) LastUsed = used;
            // The hips are in one partial skeleton only, and the belly with them.
            return;
        }
    }

    /// The belly on one pose. Returns what it used, or null when nothing could be moved.
    private string? DrawOn(hkaPose* pose, BoneSet bones, float amount)
    {
        var shape = Shape;
        // Clothes are weighted to the spine and rarely to a belly bone, so a belly drawn only by its bone pokes through
        // them. Sharing it with the spine keeps them over it, at the cost of a less round belly.
        var spineGrow = bones.Spine >= 0 ? BellyGrowth.SpineGrow(amount, shape, bones.SpineRest, bones.SpineUp) : null;
        var share = bones.Belly.Count > 0 && spineGrow is not null ? Math.Clamp(ClothesShare, 0f, 1f) : 0f;
        if (bones.Belly.Count > 0 && share < 1f)
        {
            var whole = amount;
            amount *= 1f - share;
            var hips = pose->AccessBoneModelSpace(bones.Hips, hkaPose.PropagateOrNot.DontPropagate);
            if (hips == null) return null;
            var hipsNow = new Quaternion(hips->Rotation.X, hips->Rotation.Y, hips->Rotation.Z, hips->Rotation.W);
            var move = BellyGrowth.Move(amount, shape, Quaternion.Normalize(hipsNow * Quaternion.Inverse(bones.HipsRest)));
            var moved = 0;
            foreach (var (index, rest) in bones.Belly)
                if (Put(pose, index, move, BellyGrowth.GrowOf(amount, shape, rest))) moved++;
            if (moved > 0)
            {
                var with = share > 0f && BellyGrowth.SpineGrow(whole * share, shape, bones.SpineRest, bones.SpineUp) is { } some
                    && Put(pose, bones.Spine, Vector3.Zero, some) ? " and the lower spine" : "";
                return (moved == 1 ? "a belly bone" : $"{moved} belly bones") + with;
            }
            amount = whole;
        }
        if (spineGrow is not { } grow) return null;
        return Put(pose, bones.Spine, Vector3.Zero, grow)
            ? bones.Belly.Count > 0 ? "the lower spine" : "the lower spine (this body has no belly bone)" : null;
    }

    private bool Put(hkaPose* pose, int index, Vector3 move, Vector3 grow)
    {
        if (!IsFinite(move) || !IsFinite(grow)) return false;
        var bone = pose->AccessBoneModelSpace(index, hkaPose.PropagateOrNot.DontPropagate);
        if (bone == null) return false;
        var key = ((nint)pose, index);
        // Not posed again since we wrote it: start from what it was before, not from our own result.
        var start = written.TryGetValue(key, out var last) && Same(*bone, last.Result) ? last.Base : *bone;
        var result = start;
        result.Translation.X += move.X;
        result.Translation.Y += move.Y;
        result.Translation.Z += move.Z;
        result.Scale.X *= grow.X;
        result.Scale.Y *= grow.Y;
        result.Scale.Z *= grow.Z;
        if (!float.IsFinite(result.Translation.X + result.Translation.Y + result.Translation.Z + result.Scale.X + result.Scale.Y + result.Scale.Z)) return false;
        *bone = result;
        if (written.Count > 256) written.Clear();
        written[key] = (start, result);
        return true;
    }

    private static bool IsFinite(Vector3 v) => float.IsFinite(v.X + v.Y + v.Z);

    private static bool Same(in hkQsTransformf a, in hkQsTransformf b)
        => a.Translation.X == b.Translation.X && a.Translation.Y == b.Translation.Y && a.Translation.Z == b.Translation.Z
           && a.Scale.X == b.Scale.X && a.Scale.Y == b.Scale.Y && a.Scale.Z == b.Scale.Z;

    /// The bones of a skeleton by name, looked up once: reading names makes strings, which a frame can't afford.
    private BoneSet BonesOf(hkaSkeleton* skeleton)
    {
        if (boneSets.TryGetValue((nint)skeleton, out var known)) return known;
        if (boneSets.Count > 64) boneSets.Clear();
        var set = new BoneSet();
        var names = skeleton->Bones;
        var upper = -1;
        for (var i = 0; i < names.Length; i++)
        {
            var name = names[i].Name.String;
            if (string.IsNullOrEmpty(name)) continue;
            if (name == BellyGrowth.Hips) set.Hips = i;
            else if (name == BellyGrowth.LowerSpine) set.Spine = i;
            else if (name == BellyGrowth.UpperSpine) upper = i;
            else
                foreach (var belly in BellyGrowth.BellyBones)
                    if (name == belly) set.Belly.Add((i, Rest(skeleton, i).Turn));
        }
        if (set.Hips >= 0) set.HipsRest = Rest(skeleton, set.Hips).Turn;
        if (set.Spine >= 0 && upper >= 0)
        {
            var spine = Rest(skeleton, set.Spine);
            set.SpineRest = spine.Turn;
            set.SpineUp = Rest(skeleton, upper).At - spine.At;
        }
        else set.Spine = -1;
        boneSets[(nint)skeleton] = set;
        return set;
    }

    /// Where a bone stands at rest in the model's space, from the reference pose up its parents.
    private static (Vector3 At, Quaternion Turn) Rest(hkaSkeleton* skeleton, int index)
    {
        var chain = new List<int>();
        for (var i = index; i >= 0 && i < skeleton->ReferencePose.Length && chain.Count < 64; i = i < skeleton->ParentIndices.Length ? skeleton->ParentIndices[i] : -1)
            chain.Add(i);
        var at = Vector3.Zero;
        var turn = Quaternion.Identity;
        for (var c = chain.Count - 1; c >= 0; c--)
        {
            var local = skeleton->ReferencePose[chain[c]];
            at += Vector3.Transform(new Vector3(local.Translation.X, local.Translation.Y, local.Translation.Z), turn);
            turn = Quaternion.Normalize(turn * new Quaternion(local.Rotation.X, local.Rotation.Y, local.Rotation.Z, local.Rotation.W));
        }
        return (at, turn);
    }

    public void Dispose()
    {
        targets = [];
        hook?.Dispose();
        hook = null;
    }
}
