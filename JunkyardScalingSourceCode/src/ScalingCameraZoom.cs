using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using KSP.Rendering;
using KSP.Rendering.impl;
using KSP.Rendering.Planets;
using KSP.Sim;
using KSP.Sim.Definitions;
using KSP.Sim.impl;
using UnityEngine;

namespace JunkyardScaling;

/// <summary>Expands rendering range for the current scaled craft without retaining old maxima.</summary>
internal static class ScalingCameraZoom
{
	private const float MaxDistanceMultiplier = 30f;
	// Extended range is enabled only above the atmosphere; keep the distant-view cap at 50,000 km.
	private const double MaxFarClipMeters = 50000000.0;
	// Bound saved Redux zoom tweakables even when a part is scaled to the hard size limit.
	private const double MaxCameraZoomDistanceMeters = 50000000.0;
	private static readonly Dictionary<Guid, PartScaleInfo> PartScales = new Dictionary<Guid, PartScaleInfo>();
	private static ConditionalWeakTable<Camera, CameraFarClipState> CameraFarClipStates = new ConditionalWeakTable<Camera, CameraFarClipState>();
	private static ConditionalWeakTable<CameraTweakables, CameraTweakableState> CameraTweakableStates = new ConditionalWeakTable<CameraTweakables, CameraTweakableState>();
	private static readonly List<WeakReference<Camera>> TrackedCameras = new List<WeakReference<Camera>>();
	private static readonly List<WeakReference<CameraTweakables>> TrackedTweakables = new List<WeakReference<CameraTweakables>>();
	private static int localPartsLayer = -2;
	private static int localPartsActiveLayer = -2;
	private static float maxScale = 1f;
	private static float baseFlightMaxDistance = float.NaN;
	private static double expandedFlightMaxDistance;
	private static double largestScaledPartSizeMeters;
	private static bool extendedRangeAllowed;
	private static float DistanceMultiplier => Mathf.Clamp(Mathf.Max(1f, maxScale), 1f, MaxDistanceMultiplier);

	internal readonly struct PartScaleInfo
	{
		internal readonly Guid PartId;
		internal readonly float Scale;
		internal readonly double SizeMeters;

		internal PartScaleInfo(Guid partId, float scale, double sizeMeters)
		{
			PartId = partId;
			Scale = scale;
			SizeMeters = sizeMeters;
		}
	}

	private sealed class CameraFarClipState
	{
		internal float BaseFarClipPlane;
		internal float LastAppliedFarClipPlane;
		internal float[] BaseLayerCullDistances = Array.Empty<float>();
		internal float[] LastAppliedLayerCullDistances = Array.Empty<float>();
	}

	private sealed class CameraTweakableState
	{
		internal double BaseMaxDistance;
		internal double LastAppliedMaxDistance;
	}

	internal static void ReplacePartScales(IEnumerable<PartScaleInfo> scales)
	{
		PartScales.Clear();
		UpdatePartScales(scales);
	}

	internal static void UpdatePartScales(IEnumerable<PartScaleInfo> scales)
	{
		if (scales == null) return;
		foreach (PartScaleInfo part in scales)
		{
			if (part.PartId == Guid.Empty || !ScaleRules.IsValid(part.Scale)) continue;
			if (part.Scale <= 1.001f)
				PartScales.Remove(part.PartId);
			else
				PartScales[part.PartId] = part;
		}
		RecalculateScaleRange();
	}

	internal static void UpdatePartScale(Guid partId, float scale, double sizeMeters)
	{
		if (partId == Guid.Empty || !ScaleRules.IsValid(scale)) return;
		if (scale <= 1.001f)
			PartScales.Remove(partId);
		else
			PartScales[partId] = new PartScaleInfo(partId, scale, sizeMeters);
		RecalculateScaleRange();
	}

	internal static void RemovePartScale(Guid partId)
	{
		if (partId == Guid.Empty || !PartScales.Remove(partId)) return;
		RecalculateScaleRange();
	}

	internal static void SetExtendedRangeEnabled(bool enabled)
	{
		if (!enabled)
		{
			extendedRangeAllowed = false;
			ReapplyTrackedCameraSettings();
			RestoreTrackedCameraClipState();
			return;
		}
		ReapplyTrackedCameraSettings();
	}

	private static void RecalculateScaleRange()
	{
		maxScale = 1f;
		largestScaledPartSizeMeters = 0.0;
		foreach (PartScaleInfo part in PartScales.Values)
		{
			maxScale = Mathf.Max(maxScale, part.Scale);
			if (!double.IsNaN(part.SizeMeters) && !double.IsInfinity(part.SizeMeters) && part.SizeMeters > largestScaledPartSizeMeters)
				largestScaledPartSizeMeters = part.SizeMeters;
		}
		RecalculateFlightDistance();
		ReapplyTrackedCameraSettings();
	}

	private static void RecalculateFlightDistance()
	{
		expandedFlightMaxDistance = float.IsNaN(baseFlightMaxDistance)
			? 0.0
			: baseFlightMaxDistance * DistanceMultiplier;
	}

	internal static void UpdateAtmosphereRangeContext(double cameraDistance, CelestialBodyData body)
	{
		if (!ScalingSettings.ExtendFlightRenderDistance)
		{
			extendedRangeAllowed = false;
			return;
		}
		if (body == null)
		{
			extendedRangeAllowed = true;
			return;
		}

		if (!body.hasAtmosphere || body.atmosphereDepth <= 0.0)
		{
			extendedRangeAllowed = true;
			return;
		}

		double surfaceRadius = body.radius - body.oceanAltitude;
		double altitude = cameraDistance - surfaceRadius;
		if (double.IsNaN(altitude) || double.IsInfinity(altitude)) return;

		// Hysteresis prevents repeated toggling at the top of the atmosphere.
		double enterAltitude = body.atmosphereDepth + 5000.0;
		double exitAltitude = Math.Max(0.0, body.atmosphereDepth - 2000.0);
		if (extendedRangeAllowed)
			extendedRangeAllowed = altitude >= exitAltitude;
		else
			extendedRangeAllowed = altitude >= enterAltitude;
	}

	internal static void ApplyFlightRange(ref CameraTweakables tweakables)
	{
		if (tweakables == null) return;
		CameraTweakableState state = GetCameraTweakableState(tweakables);
		RefreshCameraTweakableBaseline(tweakables, state);
		baseFlightMaxDistance = (float)state.BaseMaxDistance;
		RecalculateFlightDistance();
		// The experimental option gates zoom. The separate far-clip expansion remains
		// atmosphere-gated so larger camera range does not consume the atmosphere.
		double targetMaxDistance = state.BaseMaxDistance;
		if (ScalingSettings.ExtendFlightRenderDistance)
		{
			// maxScale and largestScaledPartSizeMeters are maintained as scaled-part data
			// loads/changes; this adds no per-frame vessel scan. Use the uncapped scale
			// ratio for zoom, then bound the persisted tweakable at 50,000 km.
			double scaleBasedDistance = state.BaseMaxDistance * Math.Max(1.0, maxScale);
			double sizeBasedDistance = largestScaledPartSizeMeters * 4.0;
			double requestedDistance = Math.Max(state.BaseMaxDistance, Math.Max(scaleBasedDistance, sizeBasedDistance));
			targetMaxDistance = Math.Max(state.BaseMaxDistance, Math.Min(MaxCameraZoomDistanceMeters, requestedDistance));
		}
		tweakables.maxDistance = targetMaxDistance;
		state.LastAppliedMaxDistance = targetMaxDistance;
	}

	private static CameraTweakableState GetCameraTweakableState(CameraTweakables tweakables)
	{
		if (CameraTweakableStates.TryGetValue(tweakables, out CameraTweakableState state)) return state;
		double currentMaxDistance = tweakables.maxDistance;
		double baseline = currentMaxDistance;
		if (!float.IsNaN(baseFlightMaxDistance) && baseFlightMaxDistance > 0f) baseline = baseFlightMaxDistance;
		state = new CameraTweakableState { BaseMaxDistance = baseline, LastAppliedMaxDistance = currentMaxDistance };
		CameraTweakableStates.Add(tweakables, state);
		TrackedTweakables.Add(new WeakReference<CameraTweakables>(tweakables));
		return state;
	}

	private static void ReapplyTrackedCameraSettings()
	{
		for (int i = TrackedTweakables.Count - 1; i >= 0; i--)
		{
			if (!TrackedTweakables[i].TryGetTarget(out CameraTweakables tweakables) || tweakables == null)
			{
				TrackedTweakables.RemoveAt(i);
				continue;
			}
			CameraTweakables current = tweakables;
			ApplyFlightRange(ref current);
		}
		for (int i = TrackedCameras.Count - 1; i >= 0; i--)
		{
			if (!TrackedCameras[i].TryGetTarget(out Camera camera) || camera == null)
			{
				TrackedCameras.RemoveAt(i);
				continue;
			}
			ExtendScaledRenderDistance(camera);
		}
	}

	private static void RestoreTrackedCameraClipState()
	{
		for (int i = TrackedCameras.Count - 1; i >= 0; i--)
		{
			if (!TrackedCameras[i].TryGetTarget(out Camera camera) || camera == null)
			{
				TrackedCameras.RemoveAt(i);
				continue;
			}
			if (!CameraFarClipStates.TryGetValue(camera, out CameraFarClipState state)) continue;
			RefreshCameraBaseline(camera, state);
			if (!Mathf.Approximately(camera.farClipPlane, state.BaseFarClipPlane))
				camera.farClipPlane = state.BaseFarClipPlane;
			float[] currentLayerCullDistances = camera.layerCullDistances ?? Array.Empty<float>();
			if (!ArraysMatch(currentLayerCullDistances, state.BaseLayerCullDistances))
				camera.layerCullDistances = (float[])state.BaseLayerCullDistances.Clone();
			state.LastAppliedFarClipPlane = state.BaseFarClipPlane;
			state.LastAppliedLayerCullDistances = (float[])state.BaseLayerCullDistances.Clone();
		}
	}

	private static void RefreshCameraTweakableBaseline(CameraTweakables tweakables, CameraTweakableState state)
	{
		double currentMaxDistance = tweakables.maxDistance;
		double changeThreshold = Math.Max(0.05, Math.Abs(state.LastAppliedMaxDistance) * 0.0001);
		if (Math.Abs(currentMaxDistance - state.LastAppliedMaxDistance) > changeThreshold)
			state.BaseMaxDistance = currentMaxDistance;
	}

	internal static void ExtendPhysicsRenderDistance(Camera camera)
	{
		if (!ScalingSettings.ExtendFlightRenderDistance) return;
		ApplyFarClipDistance(camera, RequiredFarClipPlane);
	}

	internal static double RequiredFarClipPlane
	{
		get
		{
			if (!ScalingSettings.ExtendFlightRenderDistance || !extendedRangeAllowed || PartScales.Count == 0 || expandedFlightMaxDistance <= 0.0) return 0.0;
			double required = Math.Max(expandedFlightMaxDistance * 1.25, expandedFlightMaxDistance + largestScaledPartSizeMeters * 2.5);
			return Math.Min(MaxFarClipMeters, required);
		}
	}

	internal static void ExtendScaledRenderDistance(Camera camera)
	{
		if (camera == null || !ScalingSettings.ExtendFlightRenderDistance) return;
		CameraFarClipState state = GetCameraFarClipState(camera);
		RefreshCameraBaseline(camera, state);
		double scaledBaseline = ScalingSettings.ExtendFlightRenderDistance && extendedRangeAllowed
			? Math.Min(MaxFarClipMeters, state.BaseFarClipPlane * DistanceMultiplier)
			: state.BaseFarClipPlane;
		ApplyFarClipDistance(camera, Math.Max(scaledBaseline, RequiredFarClipPlane));
	}

	private static CameraFarClipState GetCameraFarClipState(Camera camera)
	{
		if (CameraFarClipStates.TryGetValue(camera, out CameraFarClipState state)) return state;
		float[] layerCullDistances = camera.layerCullDistances ?? Array.Empty<float>();
		state = new CameraFarClipState
		{
			BaseFarClipPlane = camera.farClipPlane,
			LastAppliedFarClipPlane = camera.farClipPlane,
			BaseLayerCullDistances = (float[])layerCullDistances.Clone(),
			LastAppliedLayerCullDistances = (float[])layerCullDistances.Clone()
		};
		CameraFarClipStates.Add(camera, state);
		TrackedCameras.Add(new WeakReference<Camera>(camera));
		return state;
	}

	private static void RefreshCameraBaseline(Camera camera, CameraFarClipState state)
	{
		float currentFarClip = camera.farClipPlane;
		float changeThreshold = Mathf.Max(0.05f, state.LastAppliedFarClipPlane * 0.0001f);
		if (Mathf.Abs(currentFarClip - state.LastAppliedFarClipPlane) > changeThreshold)
			state.BaseFarClipPlane = currentFarClip;

		float[] currentLayerCullDistances = camera.layerCullDistances ?? Array.Empty<float>();
		if (!ArraysMatch(currentLayerCullDistances, state.LastAppliedLayerCullDistances))
			state.BaseLayerCullDistances = (float[])currentLayerCullDistances.Clone();
	}

	private static void ApplyFarClipDistance(Camera camera, double requiredFarClip)
	{
		if (camera == null) return;
		CameraFarClipState state = GetCameraFarClipState(camera);
		RefreshCameraBaseline(camera, state);
		float currentFarClip = camera.farClipPlane;
		float targetFarClip = Mathf.Max(state.BaseFarClipPlane, (float)Math.Min(MaxFarClipMeters, requiredFarClip));
		if (!Mathf.Approximately(currentFarClip, targetFarClip)) camera.farClipPlane = targetFarClip;
		state.LastAppliedFarClipPlane = targetFarClip;
		ApplyPartLayerCullDistances(camera, state, targetFarClip);
	}

	private static void ApplyPartLayerCullDistances(Camera camera, CameraFarClipState state, float requiredDistance)
	{
		if (localPartsLayer == -2) localPartsLayer = LayerMask.NameToLayer("Local.Parts");
		if (localPartsActiveLayer == -2) localPartsActiveLayer = LayerMask.NameToLayer("Local.PartsActive");
		float[] current = camera.layerCullDistances ?? Array.Empty<float>();
		float desiredParts = DesiredLayerDistance(state.BaseLayerCullDistances, localPartsLayer, requiredDistance);
		float desiredActive = DesiredLayerDistance(state.BaseLayerCullDistances, localPartsActiveLayer, requiredDistance);
		bool changeParts = localPartsLayer >= 0 && localPartsLayer < current.Length && !Mathf.Approximately(current[localPartsLayer], desiredParts);
		bool changeActive = localPartsActiveLayer >= 0 && localPartsActiveLayer < current.Length && !Mathf.Approximately(current[localPartsActiveLayer], desiredActive);
		if (!changeParts && !changeActive) return;

		float[] distances = (float[])state.BaseLayerCullDistances.Clone();
		if (localPartsLayer >= 0 && localPartsLayer < distances.Length) distances[localPartsLayer] = desiredParts;
		if (localPartsActiveLayer >= 0 && localPartsActiveLayer < distances.Length) distances[localPartsActiveLayer] = desiredActive;
		camera.layerCullDistances = distances;
		state.LastAppliedLayerCullDistances = distances;
	}

	private static float DesiredLayerDistance(float[] baseline, int layer, float requiredDistance)
	{
		if (layer < 0 || layer >= baseline.Length || baseline[layer] <= 0f || baseline[layer] >= requiredDistance) return layer >= 0 && layer < baseline.Length ? baseline[layer] : 0f;
		return requiredDistance;
	}

	private static bool ArraysMatch(float[] left, float[] right)
	{
		if (ReferenceEquals(left, right)) return true;
		if (left == null || right == null || left.Length != right.Length) return false;
		for (int i = 0; i < left.Length; i++)
		{
			if (!Mathf.Approximately(left[i], right[i])) return false;
		}
		return true;
	}

	internal static void Reset()
	{
		foreach (WeakReference<CameraTweakables> reference in TrackedTweakables)
		{
			if (!reference.TryGetTarget(out CameraTweakables tweakables) || tweakables == null || !CameraTweakableStates.TryGetValue(tweakables, out CameraTweakableState state)) continue;
			RefreshCameraTweakableBaseline(tweakables, state);
			tweakables.maxDistance = state.BaseMaxDistance;
		}
		foreach (WeakReference<Camera> reference in TrackedCameras)
		{
			if (!reference.TryGetTarget(out Camera camera) || camera == null || !CameraFarClipStates.TryGetValue(camera, out CameraFarClipState state)) continue;
			RefreshCameraBaseline(camera, state);
			camera.farClipPlane = state.BaseFarClipPlane;
			float[] currentLayerCullDistances = camera.layerCullDistances ?? Array.Empty<float>();
			if (!ArraysMatch(currentLayerCullDistances, state.BaseLayerCullDistances))
				camera.layerCullDistances = (float[])state.BaseLayerCullDistances.Clone();
		}
		TrackedCameras.Clear();
		TrackedTweakables.Clear();
		PartScales.Clear();
		maxScale = 1f;
		baseFlightMaxDistance = float.NaN;
		expandedFlightMaxDistance = 0.0;
		largestScaledPartSizeMeters = 0.0;
		extendedRangeAllowed = false;
		CameraFarClipStates = new ConditionalWeakTable<Camera, CameraFarClipState>();
		CameraTweakableStates = new ConditionalWeakTable<CameraTweakables, CameraTweakableState>();
		localPartsLayer = -2;
		localPartsActiveLayer = -2;
	}
}

[HarmonyPatch(typeof(FlightCameraRenderStack_Physics), "InternalApplyShotToRenderCamera", new Type[] { typeof(ICameraShot), typeof(Camera) })]
internal static class ExtendFlightPhysicsRenderDistancePatch
{
	private static void Postfix(Camera __1) => ScalingCameraZoom.ExtendPhysicsRenderDistance(__1);
}

[HarmonyPatch(typeof(FlightCameraRenderStack_Scaled), "UpdateFarClipPlane", new Type[] { typeof(Camera) })]
internal static class ExtendFlightScaledRenderDistancePatch
{
	private static void Postfix(Camera __0) => ScalingCameraZoom.ExtendScaledRenderDistance(__0);
}

[HarmonyPatch(typeof(CameraClipPlaneManager), nameof(CameraClipPlaneManager.FarClipPlane), new Type[] { typeof(double), typeof(CelestialBodyData), typeof(PQSData) })]
internal static class ExtendReduxLocalCameraFarClipPatch
{
	private static void Postfix(double __0, CelestialBodyData __1, ref float __result)
	{
		if (!ScalingSettings.ExtendFlightRenderDistance) return;
		ScalingCameraZoom.UpdateAtmosphereRangeContext(__0, __1);
		double required = ScalingCameraZoom.RequiredFarClipPlane;
		if (required > __result) __result = (float)required;
	}
}

[HarmonyPatch(typeof(FlightCameraRenderStack_Physics), "GetNearClipPlane", new Type[] { typeof(ICameraShot), typeof(Camera) })]
internal static class PreventFarClipFromInflatingNearPlanePatch
{
	private static readonly FieldInfo? DefaultNearClipPlanesField = typeof(FlightCameraRenderStack_Physics).GetField("_defaultNearClipPlanes", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);

	private static void Postfix(FlightCameraRenderStack_Physics __instance, ICameraShot __0, Camera __1, ref float __result)
	{
		if (__1 == null) return;
		float targetNearClip = 0.001f;
		if (DefaultNearClipPlanesField?.GetValue(__instance) is Dictionary<Camera, float> defaultNearClips &&
			defaultNearClips.TryGetValue(__1, out float defaultNearClip) && defaultNearClip > 0f)
			targetNearClip = defaultNearClip;
		if (__0 is ICameraNearClipProvider nearClipProvider && nearClipProvider.NearClipPlane > targetNearClip)
			targetNearClip = nearClipProvider.NearClipPlane;
		float maxNearClip = Mathf.Max(0.001f, __1.farClipPlane * 0.5f);
		__result = Mathf.Min(targetNearClip, maxNearClip);
	}
}

[HarmonyPatch(typeof(UniverseCameraManager), "GetCameraTweakables", new Type[] { typeof(FlightCameraContext) })]
internal static class ScaleAwareFlightZoomPatch
{
	private static void Postfix(ref CameraTweakables __result)
	{
		ScalingCameraZoom.ApplyFlightRange(ref __result);
	}
}
