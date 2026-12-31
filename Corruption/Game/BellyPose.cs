using System;
using System.Collections.Generic;
using System.Numerics;
using Corruption.Core;
using Dalamud.Hooking;
using FFXIVClientStructs.FFXIV.Client.Game.Character;
using FFXIVClientStructs.FFXIV.Client.Game.Object;
using FFXIVClientStructs.FFXIV.Client.Graphics.Scene;
using FFXIVClientStructs.Havok.Animation.Rig;
using FFXIVClientStructs.Havok.Common.Base.Math.QsTransform;

namespace Corruption.Game;

/// Draws a pregnant belly by moving and growing the body's belly bone each frame, after the game has posed the
/// character and before it is drawn: the place Customize+ and Slappy & Grabby change bones, and the method is Slappy's
/// (GPL-3.0). Nothing is saved to the character; with the hook off the body is as it was on the next frame.
///
/// A carrier in labour is laid on her back the same way, before her belly is drawn: every bone is carried back over
/// the hips and down to the floor, then the legs are lifted and spread.
///
/// The hook is only on while there is a belly to draw or someone to lay down, and everything it touches is checked on every frame, since an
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

    /// A character to lay on her back: where she is in the object table and who she must still be.
    public readonly record struct Lying(int ObjectIndex, uint EntityId);

    /// One leg's bones, each with everything that hangs off it, itself first.
    private sealed class LegSet
    {
        public int Thigh = -1, Knee = -1, Foot = -1, Toes = -1;
        public int[] FromThigh = [], FromKnee = [], FromFoot = [];
    }

    /// A skeleton's hips and legs, found once by name.
    private sealed class LieSet
    {
        public int Hips = -1;
        public int Count;
        public readonly LegSet[] Legs = [new(), new()];
    }

    /// Someone going down, lying, or coming back up. Only the render thread touches these.
    private sealed class LieState
    {
        public int ObjectIndex;
        public uint EntityId;
        public float Weight;
        public bool Wanted;
        public Vector3 At;
        public bool Seen;
    }

    private readonly Dictionary<nint, LieSet> lieSets = [];
    private readonly List<LieState> lieStates = [];

    /// What a pose's first written bone was left as and where its hips were before, so a pose the game didn't make
    /// again isn't laid down twice.
    private readonly Dictionary<nint, (hkQsTransformf Wrote, Vector3 Pivot)> lain = [];

    /// An arm's bones, each with everything that hangs off it, found once by name.
    private sealed class ArmSet
    {
        public int Upper = -1, Fore = -1, Hand = -1;
        public int[] FromUpper = [], FromFore = [];
    }

    private readonly Dictionary<nint, ArmSet> armSets = [];

    /// A hand on the belly: whose, and since when. Only the render thread ends it.
    private (int ObjectIndex, uint EntityId, long Since)? rub;

    /// What the upper arm was left as, so a pose the game didn't make again isn't bent twice.
    private (nint Pose, hkQsTransformf Wrote) rubWrote;

    public RubShape RubShape { get; set; } = RubShape.Default;

    /// Whether a hand is on a belly now.
    public bool Rubbing => rub is not null;

    /// Lays this character's hand on their belly and rubs it for a few seconds. Framework thread.
    public void Rub(int objectIndex, uint entityId)
    {
        rub = (objectIndex, entityId, Environment.TickCount64);
        Refresh();
    }

    /// The right arm bent so its hand lies on the belly, going round. It reaches further out over a grown belly.
    private void RubOn()
    {
        if (rub is not { } r) return;
        var elapsed = (Environment.TickCount64 - r.Since) / 1000f;
        var weight = BellyRub.Weight(elapsed);
        if (elapsed >= BellyRub.Seconds)
        {
            rub = null;
            return;
        }
        if (weight <= 0f) return;
        var manager = GameObjectManager.Instance();
        if (manager == null || r.ObjectIndex < 0 || r.ObjectIndex >= manager->Objects.IndexSorted.Length) return;
        var obj = manager->Objects.IndexSorted[r.ObjectIndex].Value;
        if (obj == null || obj->EntityId != r.EntityId || obj->DrawObject == null) return;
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
            var arm = ArmOf(pose->Skeleton);
            if (arm.Upper < 0 || arm.Fore < 0 || arm.Hand < 0) return;
            var upper = pose->AccessBoneModelSpace(arm.Upper, hkaPose.PropagateOrNot.DontPropagate);
            var hips = pose->AccessBoneModelSpace(bones.Hips, hkaPose.PropagateOrNot.DontPropagate);
            if (upper == null || hips == null) return;
            if (rubWrote.Pose == (nint)pose && SameAll(*upper, rubWrote.Wrote)) return;

            var hipsAt = new Vector3(hips->Translation.X, hips->Translation.Y, hips->Translation.Z);
            var lean = Quaternion.Normalize(new Quaternion(hips->Rotation.X, hips->Rotation.Y, hips->Rotation.Z, hips->Rotation.W) * Quaternion.Inverse(bones.HipsRest));
            var forward = Vector3.Transform(Vector3.UnitZ, lean);
            var up = Vector3.Transform(Vector3.UnitY, lean);
            var right = Vector3.Transform(Vector3.UnitX, lean);
            var amount = 0f;
            foreach (var target in targets)
                if (target.ObjectIndex == r.ObjectIndex && target.EntityId == r.EntityId) amount = target.Amount;
            var hand = BellyRub.HandAt(RubShape, hipsAt, forward, up, right, Shape.Out * Math.Min(amount, 1.5f), elapsed);

            if (!At(pose, arm.Upper, out var shoulder) || !At(pose, arm.Fore, out var elbow) || !At(pose, arm.Hand, out var wrist)) return;
            if (!IsFinite(hand) || !float.IsFinite(lean.X + lean.Y + lean.Z + lean.W)) return;
            // The elbow points out to the arm's own side and down.
            var side = MathF.Sign(Vector3.Dot(shoulder - hipsAt, right));
            var pole = right * (side == 0 ? 1f : side) - up * 0.6f - forward * 0.2f;
            var bent = BellyRub.Elbow(shoulder, hand, Vector3.Distance(shoulder, elbow), Vector3.Distance(elbow, wrist), pole);
            Turn(pose, arm.FromUpper, shoulder, LabourLie.Part(LabourLie.FromTo(elbow - shoulder, bent - shoulder), weight));
            if (!At(pose, arm.Fore, out elbow) || !At(pose, arm.Hand, out wrist)) return;
            Turn(pose, arm.FromFore, elbow, LabourLie.Part(LabourLie.FromTo(wrist - elbow, hand - elbow), weight));
            rubWrote = ((nint)pose, *upper);
            return;
        }
    }

    /// A skeleton's right arm by name, looked up once.
    private ArmSet ArmOf(hkaSkeleton* skeleton)
    {
        if (armSets.TryGetValue((nint)skeleton, out var known)) return known;
        if (armSets.Count > 64) armSets.Clear();
        var set = new ArmSet();
        var names = skeleton->Bones;
        var count = Math.Min(names.Length, skeleton->ParentIndices.Length);
        for (var i = 0; i < count; i++)
        {
            var name = names[i].Name.String;
            if (name == BellyRub.UpperArm) set.Upper = i;
            else if (name == BellyRub.Forearm) set.Fore = i;
            else if (name == BellyRub.Hand) set.Hand = i;
        }
        set.FromUpper = Below(skeleton, count, set.Upper);
        set.FromFore = Below(skeleton, count, set.Fore);
        armSets[(nint)skeleton] = set;
        return set;
    }

    /// Something of ours to put in place each frame: which client object, who it must still be, and where it goes.
    public readonly record struct Prop(ushort Index, nint Address, Vector3 At, Quaternion Turn, float Scale);

    private Prop? prop;

    private Lying[] lying = [];
    private volatile bool easing;
    private long lastFrame;

    public LieShape Lie { get; set; } = LieShape.Default;

    /// How far down the local character is, 0 standing to 1 lying, for the Debug page.
    public float LieWeight { get; private set; }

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
        if (targets.Length == 0) written.Clear();
        Refresh();
    }

    /// Who lies on their back from now on. Someone taken off the list eases back up first. Framework thread.
    public void SetLying(IReadOnlyList<Lying> wanted)
    {
        lying = [.. wanted];
        Refresh();
    }

    /// The newborn to keep in place from now on, or null for none. Framework thread.
    public void SetProp(Prop? wanted)
    {
        if (prop is null && wanted is null) return;
        prop = wanted;
        Refresh();
    }

    /// Puts the newborn where it belongs, after the game has placed it upright where its object stands.
    private void PlaceProp()
    {
        if (prop is not { } p || !float.IsFinite(p.Scale) || p.Scale <= 0f || !IsFinite(p.At)) return;
        var manager = ClientObjectManager.Instance();
        if (manager == null) return;
        var obj = manager->GetObjectByIndex(p.Index);
        if (obj == null || (nint)obj != p.Address || obj->DrawObject == null) return;
        var draw = obj->DrawObject;
        draw->Object.Position = p.At;
        draw->Object.Rotation = p.Turn;
        draw->Object.Scale = new Vector3(p.Scale);
        if (draw->GetObjectType() != FFXIVClientStructs.FFXIV.Client.Graphics.Scene.ObjectType.CharacterBase) return;
        var skeleton = ((CharacterBase*)draw)->Skeleton;
        if (skeleton == null) return;
        skeleton->Transform.Position = p.At;
        skeleton->Transform.Rotation = p.Turn;
        skeleton->Transform.Scale = new Vector3(p.Scale);
    }

    /// The hook is on while there's anything to draw, and until the last one down is back up.
    private void Refresh()
    {
        if (targets.Length == 0 && lying.Length == 0 && !easing && prop is null && rub is null)
        {
            if (hook is { IsEnabled: true }) hook.Disable();
            LieWeight = 0;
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
            LayDown();
            foreach (var target in targets) Draw(target);
            RubOn();
            PlaceProp();
        }
        catch (Exception e)
        {
            if (!loggedError)
            {
                loggedError = true;
                Plugin.Log.Error(e, "Belly growth: drawing a belly failed. It's off until the plugin reloads.");
            }
            targets = [];
            lying = [];
            prop = null;
            rub = null;
            lieStates.Clear();
            easing = false;
        }
        return hook!.Original(a1, a2, a3, a4);
    }

    // ── Lying down ───────────────────────────────────────────────────────────

    /// Everyone who should lie, a little further down each frame, and everyone who no longer should, a little further up.
    private void LayDown()
    {
        var wanted = lying;
        if (wanted.Length == 0 && lieStates.Count == 0)
        {
            easing = false;
            return;
        }
        var now = Environment.TickCount64;
        var seconds = lastFrame == 0 ? 0f : Math.Clamp((now - lastFrame) / 1000f, 0f, 0.1f);
        lastFrame = now;

        foreach (var state in lieStates) state.Wanted = false;
        foreach (var want in wanted)
        {
            LieState? state = null;
            foreach (var known in lieStates)
                if (known.EntityId == want.EntityId) state = known;
            if (state is null)
            {
                if (lieStates.Count >= 32) continue;
                lieStates.Add(state = new LieState { EntityId = want.EntityId });
            }
            state.ObjectIndex = want.ObjectIndex;
            state.Wanted = true;
        }
        for (var i = lieStates.Count - 1; i >= 0; i--)
        {
            var state = lieStates[i];
            var down = state.Wanted && CanLie(state);
            var step = seconds / LabourLie.EaseSeconds;
            state.Weight = Math.Clamp(state.Weight + (down ? step : -step), 0f, 1f);
            if (state.ObjectIndex == 0) LieWeight = state.Weight;
            if (state.Weight <= 0f)
            {
                if (!state.Wanted) lieStates.RemoveAt(i);
                continue;
            }
            LayOn(state.ObjectIndex, state.EntityId, LabourLie.Ease(state.Weight));
        }
        easing = lieStates.Count > 0;
        if (lain.Count > 512) lain.Clear();
    }

    /// Only someone standing still lies down: an emote, a seat, a mount or a walk keeps its own pose.
    private static bool CanLie(LieState state)
    {
        var manager = GameObjectManager.Instance();
        if (manager == null || state.ObjectIndex < 0 || state.ObjectIndex >= manager->Objects.IndexSorted.Length) return false;
        var obj = manager->Objects.IndexSorted[state.ObjectIndex].Value;
        if (obj == null || obj->EntityId != state.EntityId || !obj->IsCharacter()) return false;
        var at = new Vector3(obj->Position.X, obj->Position.Y, obj->Position.Z);
        var still = state.Seen && Vector3.DistanceSquared(at, state.At) < 1e-6f;
        state.At = at;
        state.Seen = true;
        return still && ((Character*)obj)->Mode == CharacterModes.Normal;
    }

    private void LayOn(int objectIndex, uint entityId, float weight)
    {
        var manager = GameObjectManager.Instance();
        if (manager == null || objectIndex < 0 || objectIndex >= manager->Objects.IndexSorted.Length) return;
        var obj = manager->Objects.IndexSorted[objectIndex].Value;
        if (obj == null || obj->EntityId != entityId || obj->DrawObject == null) return;
        if (obj->DrawObject->GetObjectType() != FFXIVClientStructs.FFXIV.Client.Graphics.Scene.ObjectType.CharacterBase) return;
        var body = (CharacterBase*)obj->DrawObject;
        if (body->GetModelType() != CharacterBase.ModelType.Human) return;
        var skeleton = body->Skeleton;
        if (skeleton == null || skeleton->PartialSkeletons == null) return;

        // The body's own pose first: it has the hips everything turns about.
        hkaPose* main = null;
        LieSet? bones = null;
        for (var p = 0; p < skeleton->PartialSkeletonCount && main == null; p++)
        {
            var pose = skeleton->PartialSkeletons[p].GetHavokPose(0);
            if (pose == null || pose->Skeleton == null) continue;
            var set = LieBonesOf(pose->Skeleton);
            if (set.Hips < 0) continue;
            main = pose;
            bones = set;
        }
        if (main == null || bones is null) return;
        var hips = main->AccessBoneModelSpace(bones.Hips, hkaPose.PropagateOrNot.DontPropagate);
        if (hips == null) return;

        var shape = Lie;
        var fresh = !(lain.TryGetValue((nint)main, out var before) && SameAll(*hips, before.Wrote));
        var pivot = fresh ? new Vector3(hips->Translation.X, hips->Translation.Y, hips->Translation.Z) : before.Pivot;
        var to = LabourLie.HipsAt(shape, pivot, weight);
        var turn = LabourLie.Tilt(shape, weight);
        if (!IsFinite(pivot) || !IsFinite(to)) return;
        if (fresh)
        {
            // Everything but the root, which stays where the character stands.
            for (var i = 1; i < bones.Count; i++) Carry(main, i, pivot, to, turn);
            foreach (var leg in bones.Legs) Bend(main, leg, shape, weight, to);
            lain[(nint)main] = (*hips, pivot);
        }

        // Hair, face and the rest hang off the body in poses of their own, in the same space.
        for (var p = 0; p < skeleton->PartialSkeletonCount; p++)
        {
            var pose = skeleton->PartialSkeletons[p].GetHavokPose(0);
            if (pose == null || pose == main || pose->Skeleton == null) continue;
            var count = pose->Skeleton->Bones.Length;
            if (count <= 0) continue;
            var first = pose->AccessBoneModelSpace(0, hkaPose.PropagateOrNot.DontPropagate);
            if (first == null) continue;
            if (lain.TryGetValue((nint)pose, out var was) && SameAll(*first, was.Wrote)) continue;
            for (var i = 0; i < count; i++) Carry(pose, i, pivot, to, turn);
            lain[(nint)pose] = (*first, pivot);
        }
    }

    /// One bone carried along with the body's turn about the hips.
    private static void Carry(hkaPose* pose, int index, Vector3 pivot, Vector3 pivotTo, Quaternion turn)
    {
        var bone = pose->AccessBoneModelSpace(index, hkaPose.PropagateOrNot.DontPropagate);
        if (bone == null) return;
        var at = LabourLie.Carry(new Vector3(bone->Translation.X, bone->Translation.Y, bone->Translation.Z), pivot, pivotTo, turn);
        var facing = Quaternion.Normalize(turn * new Quaternion(bone->Rotation.X, bone->Rotation.Y, bone->Rotation.Z, bone->Rotation.W));
        if (!IsFinite(at) || !float.IsFinite(facing.X + facing.Y + facing.Z + facing.W)) return;
        bone->Translation.X = at.X;
        bone->Translation.Y = at.Y;
        bone->Translation.Z = at.Z;
        bone->Rotation.X = facing.X;
        bone->Rotation.Y = facing.Y;
        bone->Rotation.Z = facing.Z;
        bone->Rotation.W = facing.W;
    }

    /// A leg lifted and turned out at the hip, bent at the knee until the ankle is back near the ground, and the
    /// foot laid flat.
    private static void Bend(hkaPose* pose, LegSet leg, LieShape shape, float weight, Vector3 hipsAt)
    {
        if (leg.Thigh < 0 || leg.Knee < 0 || leg.Foot < 0) return;
        if (!At(pose, leg.Thigh, out var hip) || !At(pose, leg.Knee, out var knee)) return;
        var side = hip.X - hipsAt.X;
        if (MathF.Abs(side) < 1e-4f) return;
        Turn(pose, leg.FromThigh, hip, LabourLie.Part(LabourLie.FromTo(knee - hip, LabourLie.ThighDirection(shape, side)), weight));

        if (!At(pose, leg.Knee, out knee) || !At(pose, leg.Foot, out var ankle)) return;
        var shin = LabourLie.ShinDirection(knee - hip, knee.Y, Vector3.Distance(knee, ankle), shape.AnkleHeight);
        Turn(pose, leg.FromKnee, knee, LabourLie.Part(LabourLie.FromTo(ankle - knee, shin), weight));

        if (leg.Toes < 0 || !At(pose, leg.Foot, out ankle) || !At(pose, leg.Toes, out var toes)) return;
        if (LabourLie.Flat(toes - ankle) is { } flat)
            Turn(pose, leg.FromFoot, ankle, LabourLie.Part(LabourLie.FromTo(toes - ankle, flat), weight));
    }

    private static bool At(hkaPose* pose, int index, out Vector3 at)
    {
        var bone = pose->AccessBoneModelSpace(index, hkaPose.PropagateOrNot.DontPropagate);
        at = bone == null ? default : new Vector3(bone->Translation.X, bone->Translation.Y, bone->Translation.Z);
        return bone != null && IsFinite(at);
    }

    /// Bones turned together about one point.
    private static void Turn(hkaPose* pose, int[] indices, Vector3 pivot, Quaternion turn)
    {
        if (turn == Quaternion.Identity || !float.IsFinite(turn.X + turn.Y + turn.Z + turn.W)) return;
        foreach (var index in indices) Carry(pose, index, pivot, pivot, turn);
    }

    private static bool SameAll(in hkQsTransformf a, in hkQsTransformf b)
        => a.Translation.X == b.Translation.X && a.Translation.Y == b.Translation.Y && a.Translation.Z == b.Translation.Z
           && a.Rotation.X == b.Rotation.X && a.Rotation.Y == b.Rotation.Y && a.Rotation.Z == b.Rotation.Z && a.Rotation.W == b.Rotation.W;

    /// A skeleton's hips and legs by name, looked up once.
    private LieSet LieBonesOf(hkaSkeleton* skeleton)
    {
        if (lieSets.TryGetValue((nint)skeleton, out var known)) return known;
        if (lieSets.Count > 64) lieSets.Clear();
        var set = new LieSet();
        var names = skeleton->Bones;
        set.Count = Math.Min(names.Length, skeleton->ParentIndices.Length);
        for (var i = 0; i < set.Count; i++)
        {
            var name = names[i].Name.String;
            if (string.IsNullOrEmpty(name)) continue;
            if (name == LabourLie.Hips) set.Hips = i;
            for (var side = 0; side < 2; side++)
            {
                if (name == LabourLie.Thighs[side]) set.Legs[side].Thigh = i;
                else if (name == LabourLie.Knees[side]) set.Legs[side].Knee = i;
                else if (name == LabourLie.Feet[side]) set.Legs[side].Foot = i;
                else if (name == LabourLie.Toes[side]) set.Legs[side].Toes = i;
            }
        }
        if (set.Hips >= 0)
            foreach (var leg in set.Legs)
            {
                leg.FromThigh = Below(skeleton, set.Count, leg.Thigh);
                leg.FromKnee = Below(skeleton, set.Count, leg.Knee);
                leg.FromFoot = Below(skeleton, set.Count, leg.Foot);
            }
        lieSets[(nint)skeleton] = set;
        return set;
    }

    /// A bone and everything that hangs off it. A parent always comes before its children.
    private static int[] Below(hkaSkeleton* skeleton, int count, int top)
    {
        if (top < 0) return [];
        var under = new bool[count];
        var list = new List<int>();
        for (var i = top; i < count; i++)
        {
            var parent = skeleton->ParentIndices[i];
            under[i] = i == top || (parent >= 0 && parent < count && under[parent]);
            if (under[i]) list.Add(i);
        }
        return [.. list];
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
    internal static (Vector3 At, Quaternion Turn) Rest(hkaSkeleton* skeleton, int index)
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
        lying = [];
        hook?.Dispose();
        hook = null;
    }
}
