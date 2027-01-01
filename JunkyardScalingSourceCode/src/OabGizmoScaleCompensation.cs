using System.Runtime.CompilerServices;
using HarmonyLib;
using KSP.OAB;
using UnityEngine;

namespace JunkyardScaling
{
	internal static class OabGizmoScaleCompensation
	{
		private sealed class ScaleBaseline
		{
			internal Vector3 LocalScale;
			internal IObjectAssemblyPart? ScaleOwner;
			internal bool ScaleOwnerResolved;
		}

		private static readonly ConditionalWeakTable<Transform, ScaleBaseline> MarkerBaselines = new ConditionalWeakTable<Transform, ScaleBaseline>();
		internal static void ScaleMarkersWithCraft(GameObject? positionMarker, GameObject? directionMarker, IObjectAssemblyPart? rootPart)
		{
			if (rootPart == null)
			{
				return;
			}

			IObjectAssembly? assembly = rootPart.Assembly;
			float craftScale = GetAssemblyScale(assembly, rootPart);
			ScaleMarker(positionMarker, assembly, craftScale);
			ScaleMarker(directionMarker, assembly, craftScale);
		}

		private static float GetAssemblyScale(IObjectAssembly? assembly, IObjectAssemblyPart rootPart)
		{
			if (assembly?.Parts == null || assembly.Parts.Count == 0)
			{
				return GetPartScale(rootPart);
			}

			// Geometric mean keeps uniform Assembly scaling exact while allowing a
			// Part-mode change to any one part to influence these craft-level markers
			// without letting one outlier dominate the whole display.
			double logScaleTotal = 0.0;
			int partCount = 0;
			foreach (IObjectAssemblyPart part in assembly.Parts)
			{
				if (part == null) continue;
				float partScale = GetPartScale(part);
				if (!ScaleRules.IsValid(partScale)) continue;
				logScaleTotal += System.Math.Log(partScale);
				partCount++;
			}

			return partCount > 0 ? (float)System.Math.Exp(logScaleTotal / partCount) : GetPartScale(rootPart);
		}

		private static void ScaleMarker(GameObject? marker, IObjectAssembly? assembly, float craftScale)
		{
			if (marker == null) return;
			Transform visual = marker.transform;
			if (!MarkerBaselines.TryGetValue(visual, out ScaleBaseline baseline))
			{
				baseline = new ScaleBaseline { LocalScale = visual.localScale };
				MarkerBaselines.Add(visual, baseline);
			}

			if (!baseline.ScaleOwnerResolved && assembly != null)
			{
				baseline.ScaleOwner = FindScaleOwner(visual, assembly);
				baseline.ScaleOwnerResolved = true;
			}

			// Markers may live outside the part hierarchy, or under a part that already
			// inherits scale. In either case, make their final world size follow the
			// assembly anchor's scale once, without applying the parent scale twice.
			float inheritedPartScale = GetPartScale(baseline.ScaleOwner);
			float localMultiplier = craftScale / SafeScale(inheritedPartScale);
			Vector3 desiredLocalScale = baseline.LocalScale * localMultiplier;
			if ((visual.localScale - desiredLocalScale).sqrMagnitude > 1e-10f)
			{
				visual.localScale = desiredLocalScale;
			}
		}

		private static IObjectAssemblyPart? FindScaleOwner(Transform marker, IObjectAssembly assembly)
		{
			for (Transform? ancestor = marker; ancestor != null; ancestor = ancestor.parent)
			{
				foreach (IObjectAssemblyPart part in assembly.Parts)
				{
					if (part?.PartTransform == ancestor)
					{
						return part;
					}
				}
			}
			return null;
		}

		private static float GetPartScale(IObjectAssemblyPart? part)
		{
			if (part != null && part.TryGetModule<Module_JunkyardScale>(out Module_JunkyardScale scaleModule) && scaleModule != null)
			{
				float scale = scaleModule.ScaleData.Scale;
				if (ScaleRules.IsValid(scale)) return scale;
			}
			return 1f;
		}

		private static Vector3 DivideByAbsoluteScale(Vector3 value, Vector3 divisor)
		{
			return new Vector3(
				value.x / SafeScale(divisor.x),
				value.y / SafeScale(divisor.y),
				value.z / SafeScale(divisor.z));
		}

		private static float SafeScale(float value)
		{
			value = Mathf.Abs(value);
			return float.IsNaN(value) || float.IsInfinity(value) || value < 1e-6f ? 1f : value;
		}

		internal static void KeepWorldSize(ManipulationWidget widget, IObjectAssemblyPart? controlledPart)
		{
			if (controlledPart == null)
			{
				return;
			}

			Transform partTransform = controlledPart.PartTransform;
			if (partTransform == null)
			{
				return;
			}

			Transform visual = widget.transform;
			if (visual.parent != partTransform)
			{
				return;
			}

			// Redux parents the widget to the selected part and sizes it for camera
			// distance. Cancel the selected part's full inherited scale each update.
			visual.localScale = DivideByAbsoluteScale(visual.localScale, partTransform.lossyScale);
		}

		internal static void KeepMarkerScaleSafe(GameObject? positionMarker, GameObject? directionMarker, IObjectAssemblyPart? rootPart)
		{
			try
			{
				ScaleMarkersWithCraft(positionMarker, directionMarker, rootPart);
			}
			catch
			{
				// Marker sizing is cosmetic; leave Redux's marker untouched if its hierarchy changes.
			}
		}
	}

	[HarmonyPatch(typeof(ManipulationWidget), "UpdateWidgetSizeOnCamera")]
	internal static class OabManipulationWidgetScalePatch
	{
		private static void Postfix(ManipulationWidget __instance, IObjectAssemblyPart? ___controlledPart)
		{
			try
			{
				OabGizmoScaleCompensation.KeepWorldSize(__instance, ___controlledPart);
			}
			catch
			{
				// Keep a cosmetic transform adjustment from interrupting the OAB update loop.
			}
		}
	}

	[HarmonyPatch(typeof(ObjectAssemblyMarker), "LateUpdate")]
	internal static class OabMarkerScalePatch
	{
		private static void Postfix(GameObject? ___posMarkerObject, GameObject? ___dirMarkerObject, IObjectAssemblyPart? ___rootPart)
		{
			OabGizmoScaleCompensation.KeepMarkerScaleSafe(___posMarkerObject, ___dirMarkerObject, ___rootPart);
		}
	}

	[HarmonyPatch(typeof(ObjectyAssemblyBuilderHistorian), "Undo")]
	internal static class OabUndoScaleSelectionPatch
	{
		private static void Postfix(bool __result)
		{
			if (__result)
			{
				ScalePreview.Clear();
			}
		}
	}

	[HarmonyPatch(typeof(ObjectyAssemblyBuilderHistorian), "Redo")]
	internal static class OabRedoScaleSelectionPatch
	{
		private static void Postfix(bool __result)
		{
			if (__result)
			{
				ScalePreview.Clear();
			}
		}
	}
}
