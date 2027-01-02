using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.Versioning;
using HarmonyLib;
using KSP;
using KSP.Game;
using KSP.Modules;
using KSP.OAB;
using KSP.Sim;
using KSP.Sim.Definitions;
using KSP.Sim.impl;
using KSP.Sim.ResourceSystem;
using KSP.Sim.State;
using KSP.Messages;
using Microsoft.CodeAnalysis;
using Newtonsoft.Json.Linq;
using Redux.Ecs.Components;
using SpaceWarp2.API.Configuration;
using SpaceWarp2.API.Logging;
using SpaceWarp2.API.Mods;
using SpaceWarp2.UI.API.Appbar;
using Unity.Entities;
using UnityEngine;
using UnityEngine.SceneManagement;

[assembly: CompilationRelaxations(8)]
[assembly: RuntimeCompatibility(WrapNonExceptionThrows = true)]
[assembly: Debuggable(DebuggableAttribute.DebuggingModes.IgnoreSymbolStoreSequencePoints)]
[assembly: TargetFramework(".NETStandard,Version=v2.1", FrameworkDisplayName = ".NET Standard 2.1")]
[assembly: AssemblyCompany("Jebediah Kerman, Codex")]
[assembly: AssemblyConfiguration("Release")]
[assembly: AssemblyFileVersion("1.2.6.0")]
[assembly: AssemblyInformationalVersion("1.2.6")]
[assembly: AssemblyProduct("Junkyard Scaling")]
[assembly: AssemblyTitle("Junkyard Scaling")]
[assembly: AssemblyVersion("1.2.6.0")]
namespace Microsoft.CodeAnalysis
{
	[CompilerGenerated]
	[Embedded]
	internal sealed class EmbeddedAttribute : Attribute
	{
	}
}
namespace System.Runtime.CompilerServices
{
	[CompilerGenerated]
	[Embedded]
	[AttributeUsage(AttributeTargets.Class | AttributeTargets.Property | AttributeTargets.Field | AttributeTargets.Event | AttributeTargets.Parameter | AttributeTargets.ReturnValue | AttributeTargets.GenericParameter, AllowMultiple = false, Inherited = false)]
	internal sealed class NullableAttribute : Attribute
	{
		public readonly byte[] NullableFlags;

		public NullableAttribute(byte P_0)
		{
			NullableFlags = new byte[1] { P_0 };
		}

		public NullableAttribute(byte[] P_0)
		{
			NullableFlags = P_0;
		}
	}
	[CompilerGenerated]
	[Embedded]
	[AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct | AttributeTargets.Method | AttributeTargets.Interface | AttributeTargets.Delegate, AllowMultiple = false, Inherited = false)]
	internal sealed class NullableContextAttribute : Attribute
	{
		public readonly byte Flag;

		public NullableContextAttribute(byte P_0)
		{
			Flag = P_0;
		}
	}
	[CompilerGenerated]
	[Embedded]
	[AttributeUsage(AttributeTargets.Module, AllowMultiple = false, Inherited = false)]
	internal sealed class RefSafetyRulesAttribute : Attribute
	{
		public readonly int Version;

		public RefSafetyRulesAttribute(int P_0)
		{
			Version = P_0;
		}
	}
}
namespace JunkyardScaling
{
	[HarmonyPatch(typeof(ObjectAssemblyPart), "SetParentPart")]
	internal static class AttachmentParentScalePatch
	{
		private sealed class State
		{
			public float RootWorldScale = 1f;

			public bool HadParent;

			public Vector3 RootWorldPosition;

			public bool HasRootWorldPosition;
		}

		private static void Prefix(ObjectAssemblyPart __instance, out State __state)
		{
			__state = new State();
			__state.HadParent = __instance.ParentPart != null;
			if (__instance.PartTransform != null)
			{
				__state.RootWorldScale = __instance.PartTransform.lossyScale.x;
				__state.RootWorldPosition = __instance.PartTransform.position;
				__state.HasRootWorldPosition = true;
			}
		}

		private static void Postfix(ObjectAssemblyPart __instance, IObjectAssemblyPart __0, State __state)
		{
			if (__instance.PartTransform == null || !__instance.TryGetModule<Module_JunkyardScale>(out var module) || module == null)
			{
				return;
			}
			Transform partTransform = __instance.PartTransform;
			if (__0 == null)
			{
				if (__state.HadParent && IsUsable(__state.RootWorldScale))
				{
					module.ScaleData.DetachedWorldScale = __state.RootWorldScale;
					module.ScaleData.Scale = __state.RootWorldScale;
					ScaleHierarchy.ApplyLocalScale(__instance);
					module.SynchronizeSerializedData(__instance);
					ScalingLog.Debug("[Junkyard Scaling] Detached " + __instance.PartName + " worldScale=" + __state.RootWorldScale + " localScale=" + partTransform.localScale);
				}
				return;
			}
			ScaleHierarchy.ApplyParentHierarchy(__instance);
			float num = module.ScaleData.GetVisualScale();
			float detachedWorldScale = module.ScaleData.DetachedWorldScale;
			if (IsUsable(detachedWorldScale))
			{
				float inheritedScale = ScaleHierarchy.GetInheritedScale(__instance);
				if (ScaleRules.IsValid(inheritedScale))
				{
					num = detachedWorldScale / Mathf.Abs(inheritedScale);
					module.ScaleData.Scale = detachedWorldScale;
					module.ScaleData.SetVisualScale(num);
					module.SynchronizeSerializedData(__instance);
				}
			}
			if (!IsUsable(num))
			{
				return;
			}
			module.ScaleData.CaptureNodeBaselines(__instance, num);
			ScaleHierarchy.ApplyLocalScale(__instance);
			ScaleHierarchy.RefreshNodeBaselines(__instance);
			ScaleHierarchy.ApplyDescendantLocalScales(__instance);
			if (__state.HasRootWorldPosition && __0 != null)
			{
				Vector3 positionBeforeRestore = partTransform.position;
				Vector3 restoreCorrection = __state.RootWorldPosition - positionBeforeRestore;
				if (restoreCorrection.sqrMagnitude > 1E-06f)
				{
					partTransform.position = __state.RootWorldPosition;
					ScalingLog.Debug("[Junkyard Scaling] Restored attached root position part=" + __instance.PartName +
						" parent=" + __0.PartName + " saved=" + __state.RootWorldPosition +
						" before=" + positionBeforeRestore + " correction=" + restoreCorrection);
				}
			}
			ScalingLog.Debug("[Junkyard Scaling] Parent scale sync " + __instance.PartName + " visualScale=" + num + " localScale=" + partTransform.localScale.ToString() + " worldScale=" + partTransform.lossyScale.ToString() + " inheritedScale=" + ScaleHierarchy.GetInheritedScale(__instance));
		}

		private static bool IsUsable(float value) => ScaleRules.IsValid(value);
	}
	[HarmonyPatch(typeof(ObjectAssemblyPart), "CalculateOffsetToGround")]
	internal static class VisualGroundClearancePatch
	{
		private static readonly PropertyInfo? CurrentTransformProperty = typeof(ObjectAssemblyPart).GetProperty("CurrentTransform", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);

		private static void Postfix(ObjectAssemblyPart __instance, ref float __result)
		{
			try
			{
				IObjectAssembly assembly = __instance?.Assembly;
				Transform anchorTransform = CurrentTransformProperty?.GetValue(__instance) as Transform ?? __instance?.PartTransform;
				if (assembly?.Parts == null || anchorTransform == null) return;
				bool hasScaledPart = false;
				float lowestVisiblePoint = float.PositiveInfinity;
				foreach (IObjectAssemblyPart item in assembly.Parts)
				{
					if (!(item is ObjectAssemblyPart part) || part.PartTransform == null) continue;
					if (part.TryGetModule<Module_JunkyardScale>(out Module_JunkyardScale module) && module != null && ScaleHierarchy.GetEffectiveScale(part) > 1.001f)
					{
						hasScaledPart = true;
					}
					Renderer[] renderers = part.PartTransform.GetComponentsInChildren<Renderer>(includeInactive: true);
					foreach (Renderer renderer in renderers)
					{
						if (renderer != null && renderer.enabled && renderer.gameObject.activeInHierarchy)
						{
							lowestVisiblePoint = Mathf.Min(lowestVisiblePoint, renderer.bounds.min.y);
						}
					}
				}
				if (!hasScaledPart || float.IsInfinity(lowestVisiblePoint)) return;
				float visibleClearance = anchorTransform.position.y - lowestVisiblePoint;
				if (visibleClearance > __result + 0.001f)
				{
					float colliderClearance = __result;
					__result = visibleClearance;
					ScalingLog.Debug("[Junkyard Scaling] Raised launch clearance to visible bounds collider=" + colliderClearance + " visual=" + visibleClearance + " anchor=" + __instance.PartName);
				}
			}
			catch (Exception exception)
			{
				UnityEngine.Debug.LogWarning("[Junkyard Scaling] Could not measure scaled launch clearance: " + exception.GetBaseException().Message);
			}
		}
	}
	[HarmonyPatch(typeof(ObjectAssemblyVisualBuilder), "RestoreAttachmentsAndTransforms")]
	internal static class SavedAttachmentOffsetRestorePatch
	{
		private static readonly List<ObjectAssemblyPart> PendingParts = new List<ObjectAssemblyPart>();

		private static readonly HashSet<ObjectAssemblyPart> VisualScaleRestored = new HashSet<ObjectAssemblyPart>();

		private static int framesToWait;

		private static int attemptsRemaining;

		private static void Postfix(Dictionary<IGGuid, KeyValuePair<SerializedPart, IObjectAssemblyPart>> __1)
		{
			PendingParts.Clear();
			VisualScaleRestored.Clear();
			if (__1 != null)
			{
				foreach (KeyValuePair<SerializedPart, IObjectAssemblyPart> pair in __1.Values)
				{
					if (pair.Value is ObjectAssemblyPart part && part.PartTransform != null)
					{
						PendingParts.Add(part);
					}
				}
			}
			framesToWait = 8;
			attemptsRemaining = 12;
			ScalingLog.Debug("[Junkyard Scaling] Queued delayed attachment restore serializedParts=" + (__1?.Count ?? 0) + " references=" + PendingParts.Count);
		}

		internal static void ApplyPending()
		{
			if (PendingParts.Count == 0)
			{
				return;
			}
			if (framesToWait > 0)
			{
				framesToWait--;
				return;
			}
			int checkedCount = 0;
			int correctedCount = 0;
			int visualScaleRestored = 0;
			bool unresolved = false;
			foreach (ObjectAssemblyPart part in PendingParts)
			{
				if (part == null)
				{
					continue;
				}
				if (part.PartTransform == null || !part.IsFinalized || !part.TryGetModule<Module_JunkyardScale>(out var module) || module == null)
				{
					unresolved = true;
					continue;
				}
				Data_JunkyardScale data = module.ScaleData;
				if (!VisualScaleRestored.Contains(part))
				{
					try
					{
						data.UpgradeVisualScale();
						if (ScaleRules.IsValid(data.Scale) && Module_JunkyardScale.NeedsGeometryRestore(data))
						{
							ScaleHierarchy.ApplyParentHierarchy(part);
							ScaleHierarchy.ApplyLocalScale(part);
							if (part.Nodes != null)
							{
								OabGeometryAdapter.Capture(part, module.gameObject.transform, data.Scale, data.Nodes, part.PartTransform).Apply(data.Scale);
							}
							visualScaleRestored++;
							ScalingLog.Debug("[Junkyard Scaling] Reapplied saved OAB visual scale after transform restore part=" + part.PartName + " scale=" + data.Scale + " visualScale=" + data.GetVisualScale() + " effectiveScale=" + ScaleHierarchy.GetEffectiveScale(part));
						}
						VisualScaleRestored.Add(part);
					}
					catch (Exception exception)
					{
						unresolved = true;
						UnityEngine.Debug.LogWarning("[Junkyard Scaling] Deferred OAB visual restore failed for " + part.PartName + ": " + exception.GetBaseException().Message);
						continue;
					}
				}
				ScaleHierarchy.ApplyDescendantLocalScales(part);
				if (!data.HasSavedAttachmentOffset)
				{
					continue;
				}
				IObjectAssemblyPart parent = part.ParentPart;
				if (parent == null || parent.PartTransform == null)
				{
					unresolved = true;
					continue;
				}
				IObjectAssemblyPartNode parentNode = part.ParentNodeConnectedToMe;
				Vector3 anchorPosition;
				if (data.SavedAttachmentOffsetUsesNode)
				{
					if (parentNode == null || parentNode.NodeTransform == null)
					{
						unresolved = true;
						continue;
					}
					anchorPosition = parentNode.WorldPosition;
				}
				else
				{
					anchorPosition = parent.WorldPosition;
				}
				checkedCount++;
				Vector3 desiredPosition = anchorPosition + parent.PartTransform.rotation * data.SavedAttachmentOffset;
				Vector3 currentPosition = part.WorldPosition;
				Vector3 correction = desiredPosition - currentPosition;
				if (correction.sqrMagnitude > 1E-06f)
				{
					part.WorldPosition = desiredPosition;
					correctedCount++;
					ScalingLog.Debug("[Junkyard Scaling] Restored delayed attachment offset part=" + part.PartName + " parent=" + parent.PartName + " node=" + data.SavedAttachmentOffsetUsesNode + " saved=" + data.SavedAttachmentOffset + " before=" + currentPosition + " correction=" + correction);
				}
			}
			if (attemptsRemaining > 0)
			{
				attemptsRemaining--;
				framesToWait = 8;
				return;
			}
			ScalingLog.Debug("[Junkyard Scaling] Completed delayed attachment restore checked=" + checkedCount + " corrected=" + correctedCount + " visuals=" + visualScaleRestored + " unresolved=" + unresolved);
			PendingParts.Clear();
			VisualScaleRestored.Clear();
		}

		internal static void ClearPending()
		{
			PendingParts.Clear();
			VisualScaleRestored.Clear();
			framesToWait = 0;
			attemptsRemaining = 0;
		}
	}
	[HarmonyPatch(typeof(ObjectAssemblyBuilder), "OnLateUpdate")]
	internal static class SavedAttachmentOffsetLateUpdatePatch
	{
		private static void Postfix()
		{
			SavedAttachmentOffsetRestorePatch.ApplyPending();
		}
	}
	[HarmonyPatch(typeof(Module_Fairing), "OnEnterEdit")]
	internal static class FairingRadiusLimitsEnterEditPatch
	{
		private static void Prefix(Module_Fairing __instance)
		{
			FairingRadiusLimits.BeginEdit(__instance);
		}

		private static void Postfix(Module_Fairing __instance)
		{
			FairingRadiusLimits.ApplyScaled(__instance);
		}
	}
	[HarmonyPatch(typeof(Module_Fairing), "OnExitEdit")]
	internal static class FairingRadiusLimitsExitEditPatch
	{
		private static void Prefix(Module_Fairing __instance, bool __0)
		{
			FairingRadiusLimits.FinishEdit(__instance, __0);
		}
	}
	internal static class FairingRadiusLimits
	{
		private sealed class Baseline
		{
			public float BaseRadius;
			public float CloseRadius;
			public float MaxRadius;
			public float RuntimeCloseRadius;
			public float AppliedScale = 1f;
		}

		private sealed class SectionSnapshot
		{
			public FairingCrossSection Section = null!;
			public float Radius;
			public float Height;
			public float DefaultRadius;
			public float DefaultHeight;
		}

		private sealed class EditSession
		{
			public bool NormalizeAllSections;
			public List<SectionSnapshot> Sections = new List<SectionSnapshot>();
		}

		private static readonly ConditionalWeakTable<Module_Fairing, Baseline> Baselines = new ConditionalWeakTable<Module_Fairing, Baseline>();
		private static readonly ConditionalWeakTable<Module_Fairing, EditSession> EditSessions = new ConditionalWeakTable<Module_Fairing, EditSession>();
		private static readonly FieldInfo? DataField = typeof(Module_Fairing).GetField("_dataFairing", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
		private static readonly FieldInfo? RuntimeCloseRadiusField = typeof(Module_Fairing).GetField("_closeRadius", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);

		internal static void BeginEdit(Module_Fairing fairing)
		{
			if (fairing == null || DataField?.GetValue(fairing) is not Data_Fairing data) return;
			try
			{
				EditSessions.Remove(fairing);
				EditSession session = new EditSession
				{
					NormalizeAllSections = data.CrossSections == null || data.CrossSections.Count == 0
				};
				if (data.CrossSections != null)
				{
					foreach (FairingCrossSection section in data.CrossSections)
					{
						if (section == null) continue;
						session.Sections.Add(new SectionSnapshot
						{
							Section = section,
							Radius = section.Radius,
							Height = section.Height,
							DefaultRadius = section.DefaultRadius,
							DefaultHeight = section.DefaultHeight
						});
					}
				}
				EditSessions.Add(fairing, session);
			}
			catch (Exception exception)
			{
				UnityEngine.Debug.LogWarning("[Junkyard Scaling] Could not snapshot fairing sections before editing: " + exception.GetBaseException().Message);
			}
			ApplyScaled(fairing, data);
		}

		internal static void ApplyScaled(Module_Fairing fairing)
		{
			if (fairing == null || DataField?.GetValue(fairing) is not Data_Fairing data) return;
			ApplyScaled(fairing, data);
		}

		private static void ApplyScaled(Module_Fairing fairing, Data_Fairing data)
		{
			try
			{
				if (!Baselines.TryGetValue(fairing, out Baseline baseline))
				{
					baseline = new Baseline
					{
						BaseRadius = data.BaseRadius,
						CloseRadius = data.CloseRadius,
						MaxRadius = data.MaxRadius,
						RuntimeCloseRadius = RuntimeCloseRadiusField?.GetValue(fairing) is float closeRadius ? closeRadius : data.CloseRadius
					};
					Baselines.Add(fairing, baseline);
				}
				float scale = fairing.GetComponent<Module_JunkyardScale>()?.ScaleData.Scale ?? 1f;
				if (fairing.OABPart is ObjectAssemblyPart part) scale = ScaleHierarchy.GetEffectiveScale(part);
				if (!ScaleRules.IsValid(scale)) return;
				baseline.AppliedScale = scale;
				data.BaseRadius = baseline.BaseRadius * scale;
				data.CloseRadius = baseline.CloseRadius * scale;
				data.MaxRadius = baseline.MaxRadius * scale;
				RuntimeCloseRadiusField?.SetValue(fairing, baseline.RuntimeCloseRadius * scale);
			}
			catch (Exception exception)
			{
				UnityEngine.Debug.LogWarning("[Junkyard Scaling] Could not scale fairing radius limits: " + exception.GetBaseException().Message);
			}
		}

		internal static void FinishEdit(Module_Fairing fairing, bool committed)
		{
			if (fairing == null || DataField?.GetValue(fairing) is not Data_Fairing data) return;
			try
			{
				if (committed && Baselines.TryGetValue(fairing, out Baseline baseline) && EditSessions.TryGetValue(fairing, out EditSession session) && data.CrossSections != null)
				{
					float scale = baseline.AppliedScale;
					if (ScaleRules.IsValid(scale) && Math.Abs(scale - 1f) > 0.001f)
					{
						float inverseScale = 1f / scale;
						foreach (FairingCrossSection section in data.CrossSections)
						{
							if (section == null) continue;
							SectionSnapshot? snapshot = session.Sections.Find(item => ReferenceEquals(item.Section, section));
							if (session.NormalizeAllSections || snapshot == null)
							{
								section.Radius *= inverseScale;
								section.Height *= inverseScale;
								section.DefaultRadius *= inverseScale;
								section.DefaultHeight *= inverseScale;
								continue;
							}
							if (Math.Abs(section.Radius - snapshot.Radius) > 0.0001f) section.Radius *= inverseScale;
							if (Math.Abs(section.Height - snapshot.Height) > 0.0001f) section.Height *= inverseScale;
							if (Math.Abs(section.DefaultRadius - snapshot.DefaultRadius) > 0.0001f) section.DefaultRadius *= inverseScale;
							if (Math.Abs(section.DefaultHeight - snapshot.DefaultHeight) > 0.0001f) section.DefaultHeight *= inverseScale;
						}
					}
				}
			}
			catch (Exception exception)
			{
				UnityEngine.Debug.LogWarning("[Junkyard Scaling] Could not normalize saved fairing sections: " + exception.GetBaseException().Message);
			}
			finally
			{
				if (Baselines.TryGetValue(fairing, out Baseline baseline))
				{
					data.BaseRadius = baseline.BaseRadius;
					data.CloseRadius = baseline.CloseRadius;
					data.MaxRadius = baseline.MaxRadius;
					RuntimeCloseRadiusField?.SetValue(fairing, baseline.RuntimeCloseRadius);
				}
				EditSessions.Remove(fairing);
			}
		}
	}
	[Serializable]
	public class Data_JunkyardScale : ModuleData
	{
		[Serializable]
		public class ModuleFieldBaseline
		{
			public string DataType = "";
			public string FieldName = "";
			public double Value;
			public double ScaleExponent;
			public double ScaleMultiplier = 1.0;
		}

		[Serializable]
		public class ResourceBaseline
		{
			public string Name = "";

			public double Capacity;
		}

		[Serializable]
		public class NodeBaseline
		{
			public string Tag = "";

			public Vector3 Position;
		}

		public float Scale = 1f;

		public float VisualScale = 1f;

		public int VisualScaleVersion;

		public float DetachedWorldScale;

		public double OriginalDryMass;

		public float BaseDimensionMeters;

		public int BaseDimensionVersion;

		public bool ScalePartProperties = true;

		public int ScalePartPropertiesVersion;

		public int EngineThrustBaselineVersion;

		public string[] EngineThrustModeIds = Array.Empty<string>();

		public float[] EngineMinThrustBaseline = Array.Empty<float>();

		public float[] EngineMaxThrustBaseline = Array.Empty<float>();

		public int EngineFuelFlowBaselineVersion;

		public float EngineMinFuelFlowBaseline;

		public float EngineMaxFuelFlowBaseline;

		public int StructuralBaselineVersion;

		public float CrashToleranceBaseline;

		public double BreakingForceBaseline;

		public double BreakingTorqueBaseline;

		public int DecouplerImpulseBaselineVersion;

		public float DecouplerEjectionForceBaseline;

		public float DecouplerImpulseBaseline;

		public int SolarPanelEfficiencyBaselineVersion;

		public float SolarPanelEfficiencyBaseline;

		public int ModuleFieldBaselineVersion;

		public List<ModuleFieldBaseline> ModuleFieldBaselines = new List<ModuleFieldBaseline>();

		public List<ResourceBaseline> Resources = new List<ResourceBaseline>();

		public List<NodeBaseline> Nodes = new List<NodeBaseline>();

		public bool GetScalePartProperties() => ScalePartPropertiesVersion < 1 || ScalePartProperties;

		public void SetScalePartProperties(bool value)
		{
			ScalePartProperties = value;
			ScalePartPropertiesVersion = 1;
		}

		public int NodeBaselineVersion;

		public bool HasSavedAttachmentOffset;

		public bool SavedAttachmentOffsetUsesNode;

		public Vector3 SavedAttachmentOffset;

		public override Type ModuleType => typeof(Module_JunkyardScale);

		public EntityManager GetBoundManager()
		{
			return BoundEntityManager;
		}

		public float GetVisualScale()
		{
			if (VisualScaleVersion < 1)
			{
				return Scale;
			}
			return VisualScale;
		}

		public void SetVisualScale(float value)
		{
			VisualScale = value;
			VisualScaleVersion = 1;
			DetachedWorldScale = 0f;
		}

		public void UpgradeVisualScale()
		{
			if (VisualScaleVersion < 1)
			{
				VisualScale = Scale;
				VisualScaleVersion = 1;
			}
		}

		public void CaptureNodeBaselines(ObjectAssemblyPart part, float currentScale = 1f)
		{
			if (NodeBaselineVersion >= 1)
			{
				List<NodeBaseline> nodes = Nodes;
				if (nodes != null && nodes.Count > 0)
				{
					return;
				}
			}
			Nodes = new List<NodeBaseline>();
			PartCore partCore = ((!(part?.PartTransform != null)) ? null : part.PartTransform.GetComponent<CorePartData>()?.Core);
			if (partCore?.data?.attachNodes != null)
			{
				foreach (AttachNodeDefinition attachNode in partCore.data.attachNodes)
				{
					Nodes.Add(new NodeBaseline
					{
						Tag = attachNode.nodeID,
						Position = attachNode.position
					});
				}
			}
			if (Nodes.Count > 0)
			{
				NodeBaselineVersion = 1;
			}
			else
			{
				if (part?.Nodes == null || part.PartTransform == null)
				{
					return;
				}
				foreach (IObjectAssemblyPartNode node in part.Nodes)
				{
					if (!(node?.NodeTransform == null))
					{
						Nodes.Add(new NodeBaseline
						{
							Tag = (node.NodeTag ?? ""),
							Position = part.PartTransform.InverseTransformPoint(node.NodeTransform.position)
						});
					}
				}
				if (Nodes.Count > 0)
				{
					NodeBaselineVersion = 1;
				}
			}
		}

		public void CaptureResources(PartData part)
		{
			OriginalDryMass = part.mass;
			Resources = new List<ResourceBaseline>();
			if (part.resourceContainers == null)
			{
				return;
			}
			foreach (ContainedResourceDefinition resourceContainer in part.resourceContainers)
			{
				if (resourceContainer != null && !string.IsNullOrEmpty(resourceContainer.name))
				{
					Resources.Add(new ResourceBaseline
					{
						Name = resourceContainer.name,
						Capacity = resourceContainer.capacityUnits
					});
				}
			}
		}

		public override void Copy(ModuleData source)
		{
			base.Copy(source);
			if (source is Data_JunkyardScale data_JunkyardScale)
			{
				Scale = data_JunkyardScale.Scale;
				VisualScale = data_JunkyardScale.VisualScale;
				VisualScaleVersion = data_JunkyardScale.VisualScaleVersion;
				DetachedWorldScale = data_JunkyardScale.DetachedWorldScale;
				OriginalDryMass = data_JunkyardScale.OriginalDryMass;
				BaseDimensionMeters = data_JunkyardScale.BaseDimensionMeters;
				BaseDimensionVersion = data_JunkyardScale.BaseDimensionVersion;
				ScalePartProperties = data_JunkyardScale.ScalePartProperties;
				ScalePartPropertiesVersion = data_JunkyardScale.ScalePartPropertiesVersion;
				EngineThrustBaselineVersion = data_JunkyardScale.EngineThrustBaselineVersion;
				EngineThrustModeIds = (string[])(data_JunkyardScale.EngineThrustModeIds?.Clone() ?? Array.Empty<string>());
				EngineMinThrustBaseline = (float[])(data_JunkyardScale.EngineMinThrustBaseline?.Clone() ?? Array.Empty<float>());
				EngineMaxThrustBaseline = (float[])(data_JunkyardScale.EngineMaxThrustBaseline?.Clone() ?? Array.Empty<float>());
				EngineFuelFlowBaselineVersion = data_JunkyardScale.EngineFuelFlowBaselineVersion;
				EngineMinFuelFlowBaseline = data_JunkyardScale.EngineMinFuelFlowBaseline;
				EngineMaxFuelFlowBaseline = data_JunkyardScale.EngineMaxFuelFlowBaseline;
				StructuralBaselineVersion = data_JunkyardScale.StructuralBaselineVersion;
				CrashToleranceBaseline = data_JunkyardScale.CrashToleranceBaseline;
				BreakingForceBaseline = data_JunkyardScale.BreakingForceBaseline;
				BreakingTorqueBaseline = data_JunkyardScale.BreakingTorqueBaseline;
				DecouplerImpulseBaselineVersion = data_JunkyardScale.DecouplerImpulseBaselineVersion;
				DecouplerEjectionForceBaseline = data_JunkyardScale.DecouplerEjectionForceBaseline;
				DecouplerImpulseBaseline = data_JunkyardScale.DecouplerImpulseBaseline;
				SolarPanelEfficiencyBaselineVersion = data_JunkyardScale.SolarPanelEfficiencyBaselineVersion;
				SolarPanelEfficiencyBaseline = data_JunkyardScale.SolarPanelEfficiencyBaseline;
				ModuleFieldBaselineVersion = data_JunkyardScale.ModuleFieldBaselineVersion;
				ModuleFieldBaselines = data_JunkyardScale.ModuleFieldBaselines?.ConvertAll(b => new ModuleFieldBaseline
				{
					DataType = b.DataType,
					FieldName = b.FieldName,
					Value = b.Value,
					ScaleExponent = b.ScaleExponent,
					ScaleMultiplier = b.ScaleMultiplier
				}) ?? new List<ModuleFieldBaseline>();
				Resources = data_JunkyardScale.Resources?.ConvertAll((ResourceBaseline r) => new ResourceBaseline
				{
					Name = r.Name,
					Capacity = r.Capacity
				}) ?? new List<ResourceBaseline>();
				Nodes = data_JunkyardScale.Nodes?.ConvertAll((NodeBaseline n) => new NodeBaseline
				{
					Tag = n.Tag,
					Position = n.Position
				}) ?? new List<NodeBaseline>();
				NodeBaselineVersion = data_JunkyardScale.NodeBaselineVersion;
				HasSavedAttachmentOffset = data_JunkyardScale.HasSavedAttachmentOffset;
				SavedAttachmentOffsetUsesNode = data_JunkyardScale.SavedAttachmentOffsetUsesNode;
				SavedAttachmentOffset = data_JunkyardScale.SavedAttachmentOffset;
			}
		}
	}
	internal static class ModuleFieldScaling
	{
		private readonly struct Rule
		{
			public readonly string DataType;
			public readonly string FieldName;
			public readonly double Exponent;
			public readonly double Multiplier;

			public Rule(string dataType, string fieldName, double exponent, double multiplier = 1.0)
			{
				DataType = "KSP.Modules." + dataType;
				FieldName = fieldName;
				Exponent = exponent;
				Multiplier = multiplier;
			}
		}

		private static readonly Rule[] Rules =
		{
			new Rule("Data_ReactionWheel", "PitchTorque", 2.0),
			new Rule("Data_ReactionWheel", "YawTorque", 2.0),
			new Rule("Data_ReactionWheel", "RollTorque", 2.0),
			new Rule("Data_Transmitter", "CommunicationRange", 1.0),
			new Rule("Data_RCS", "maxThrust", 2.0, ScaleRules.RcsThrustMultiplier),
			new Rule("Data_DockingNode", "MinDistanceToReengage", 1.0),
			new Rule("Data_DockingNode", "AcquireRange", 1.0),
			new Rule("Data_DockingNode", "CaptureRange", 1.0),
			new Rule("Data_DockingNode", "UndockEjectionForce", 3.0),
			new Rule("Data_DockingNode", "AcquireForce", 2.0),
			new Rule("Data_DockingNode", "AcquireTorque", 3.0),
			new Rule("Data_DockingNode", "AcquireTorqueRoll", 3.0),
			new Rule("Data_CargoBay", "lookUpRadius", 1.0),
			new Rule("Data_CargoBay", "BayInternalLength", 1.0),
			new Rule("Data_Parachute", "areaDeployed", 2.0),
			new Rule("Data_ResourceIntake", "area", 2.0),
			new Rule("Data_ResourceIntake", "intakeSpeed", 1.0),
			new Rule("Data_WheelBase", "Radius", 1.0),
			new Rule("Data_WheelSuspension", "maximumLoad", 3.0, ScaleRules.WheelStressToleranceMultiplier),
			new Rule("Data_WheelMotor", "MaxTorque", 3.0),
			new Rule("Data_WheelMotor", "MaxDriveTorque", 3.0),
			new Rule("Data_WheelBrakes", "MaxBrakeTorque", 3.0),
			new Rule("Data_WheelLock", "MaxTorque", 3.0),
			new Rule("Data_WheelMotorSteering", "SteeringTorque", 3.0)
		};

		private const string ResourceConverterRatePrefix = "$ResourceConverterRate$";

		private static readonly MethodInfo MemberwiseCloneMethod = typeof(object).GetMethod("MemberwiseClone", BindingFlags.Instance | BindingFlags.NonPublic)!;

		private static readonly MethodInfo? ResourceConverterRefreshIngredientDataStructuresMethod = typeof(PartComponentModule_ResourceConverter).GetMethod("RefreshIngredientDataStructures", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);

		private static readonly FieldInfo? ResourceConverterSimulationDataField = typeof(PartComponentModule_ResourceConverter).GetField("_dataResourceConverter", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);

		private static readonly MethodInfo? MineSetupIngredientDataStructuresMethod = typeof(Redux.Modules.PartComponentModule_Mine).GetMethod("SetupIngredientDataStructures", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);

		private static readonly MethodInfo? MineSetResourceRatesMethod = typeof(Redux.Modules.PartComponentModule_Mine).GetMethod("SetResourceRates", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);

		private static readonly FieldInfo? MineSimulationDataField = typeof(Redux.Modules.PartComponentModule_Mine).GetField("_dataMine", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);

		internal static int Capture(IEnumerable<SerializedPartModule>? modules, List<Data_JunkyardScale.ModuleFieldBaseline> baselines)
		{
			if (modules == null) return 0;
			HashSet<string> existing = new HashSet<string>(baselines.Select(b => b.DataType + "|" + b.FieldName), StringComparer.Ordinal);
			int captured = 0;
			foreach (SerializedPartModule module in modules)
			{
				if (module.ModuleData == null) continue;
				foreach (SerializedModuleData serializedData in module.ModuleData)
				{
					object? data = serializedData.DataObject;
					if (data == null) continue;
					captured += CaptureDataObject(data, baselines, existing);
				}
			}
			return captured;
		}

		private static bool TryGetRule(string dataType, string fieldName, out Rule rule)
		{
			for (int i = 0; i < Rules.Length; i++)
			{
				if (string.Equals(Rules[i].DataType, dataType, StringComparison.Ordinal) &&
					string.Equals(Rules[i].FieldName, fieldName, StringComparison.Ordinal))
				{
					rule = Rules[i];
					return true;
				}
			}
			rule = default;
			return false;
		}

		internal static int CaptureFromPartComponent(PartComponent? part, List<Data_JunkyardScale.ModuleFieldBaseline> baselines, out bool completed)
		{
			completed = false;
			if (part == null) return 0;
			HashSet<string> existing = new HashSet<string>(baselines.Select(b => b.DataType + "|" + b.FieldName), StringComparer.Ordinal);
			int captured = 0;
			try
			{
				FieldInfo? modulesField = typeof(PartComponent).GetField("_modulesByType", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
				object? moduleMap = modulesField?.GetValue(part);
				if (!(moduleMap is System.Collections.IEnumerable modules)) return 0;
				foreach (object item in modules)
				{
					object? moduleValue = ReadMember(item, "Value");
					if (moduleValue is not PartComponentModule module) continue;
					object? moduleDataList = ReadMember(module, "DataModules");
					if (moduleDataList is not System.Collections.IEnumerable dataEntries) continue;
					foreach (object dataEntry in dataEntries)
					{
						object? data = dataEntry as ModuleData ?? ReadMember(dataEntry, "Value");
						if (data != null) captured += CaptureDataObject(data, baselines, existing);
					}
				}
				completed = true;
			}
			catch (Exception exception)
			{
				UnityEngine.Debug.LogWarning("[Junkyard Scaling] Could not read SDK module baselines from flight part: " + exception.GetBaseException().Message);
			}
			return captured;
		}

		private static int CaptureDataObject(object data, List<Data_JunkyardScale.ModuleFieldBaseline> baselines, HashSet<string> existing)
		{
			string dataType = data.GetType().FullName ?? data.GetType().Name;
			int captured = 0;
			if (data is Data_ResourceConverter resourceConverter)
				captured += CaptureResourceConverterRates(resourceConverter, dataType, baselines, existing);
			else if (data is Redux.Modules.Data_Mine mineData)
				captured += CaptureMineRates(mineData, dataType, baselines, existing);
			for (int i = 0; i < Rules.Length; i++)
			{
				Rule rule = Rules[i];
				if (!string.Equals(rule.DataType, dataType, StringComparison.Ordinal)) continue;
				string key = dataType + "|" + rule.FieldName;
				FieldInfo? field = data.GetType().GetField(rule.FieldName, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
				if (field == null || !IsNumeric(field.FieldType)) continue;
				try
				{
					double value = Convert.ToDouble(field.GetValue(data));
					if (double.IsNaN(value) || double.IsInfinity(value)) continue;
					bool positiveIntakeBaseline = rule.DataType == "KSP.Modules.Data_ResourceIntake" &&
						(rule.FieldName == "area" || rule.FieldName == "intakeSpeed");
					if (positiveIntakeBaseline && value <= 0.0) continue;
					if (!existing.Add(key))
					{
						// Older saves can contain a zero captured before Redux finished
						// initializing intake data. Replace that unusable baseline once the
						// live module exposes its configured positive value.
						if (positiveIntakeBaseline)
						{
							Data_JunkyardScale.ModuleFieldBaseline? oldBaseline = baselines.FirstOrDefault(b => b.DataType == dataType && b.FieldName == rule.FieldName);
							if (oldBaseline != null && oldBaseline.Value <= 0.0)
							{
								oldBaseline.Value = value;
								oldBaseline.ScaleExponent = rule.Exponent;
								oldBaseline.ScaleMultiplier = rule.Multiplier;
								captured++;
							}
						}
						continue;
					}
					baselines.Add(new Data_JunkyardScale.ModuleFieldBaseline
					{
						DataType = dataType,
						FieldName = rule.FieldName,
						Value = value,
						ScaleExponent = rule.Exponent,
						ScaleMultiplier = rule.Multiplier
					});
					captured++;
				}
				catch { }
			}
			return captured;
		}

		private static int CaptureResourceConverterRates(Data_ResourceConverter converter, string dataType, List<Data_JunkyardScale.ModuleFieldBaseline> baselines, HashSet<string> existing)
		{
			if (converter.FormulaDefinitions == null) return 0;
			int captured = 0;
			for (int formulaIndex = 0; formulaIndex < converter.FormulaDefinitions.Count; formulaIndex++)
			{
				ResourceConverterFormulaDefinition formula = converter.FormulaDefinitions[formulaIndex];
				if (formula == null) continue;
				captured += CaptureResourceFormulaRates(formula, formulaIndex, dataType, baselines, existing);
			}
			return captured;
		}

		private static int CaptureMineRates(Redux.Modules.Data_Mine mine, string dataType, List<Data_JunkyardScale.ModuleFieldBaseline> baselines, HashSet<string> existing)
		{
			ResourceConverterFormulaDefinition? formula = mine.MiningFormulaDefinition;
			return formula == null ? 0 : CaptureResourceFormulaRates(formula, 0, dataType, baselines, existing);
		}

		private static int CaptureResourceFormulaRates(ResourceConverterFormulaDefinition formula, int formulaIndex, string dataType, List<Data_JunkyardScale.ModuleFieldBaseline> baselines, HashSet<string> existing)
		{
			int captured = CaptureResourceSettings(formula.InputResources, formulaIndex, input: true, dataType, baselines, existing);
			captured += CaptureResourceSettings(formula.OutputResources, formulaIndex, input: false, dataType, baselines, existing);
			return captured;
		}

		private static int CaptureResourceSettings(List<PartModuleResourceSetting>? settings, int formulaIndex, bool input, string dataType, List<Data_JunkyardScale.ModuleFieldBaseline> baselines, HashSet<string> existing)
		{
			if (settings == null) return 0;
			int captured = 0;
			for (int settingIndex = 0; settingIndex < settings.Count; settingIndex++)
			{
				PartModuleResourceSetting setting = settings[settingIndex];
				if (float.IsNaN(setting.Rate) || float.IsInfinity(setting.Rate) || setting.Rate == 0f) continue;
				string fieldName = ResourceConverterRatePath(formulaIndex, input, settingIndex);
				string key = dataType + "|" + fieldName;
				if (!existing.Add(key)) continue;
				baselines.Add(new Data_JunkyardScale.ModuleFieldBaseline
				{
					DataType = dataType,
					FieldName = fieldName,
					Value = setting.Rate,
					ScaleExponent = 3.0,
					ScaleMultiplier = 1.0
				});
				captured++;
			}
			return captured;
		}

		private static string ResourceConverterRatePath(int formulaIndex, bool input, int settingIndex)
		{
			return ResourceConverterRatePrefix + formulaIndex + ":" + (input ? "I" : "O") + ":" + settingIndex;
		}

		private static bool IsResourceConverterRatePath(string fieldName)
		{
			return fieldName != null && fieldName.StartsWith(ResourceConverterRatePrefix, StringComparison.Ordinal);
		}

		private static bool TrySetResourceConverterRate(object data, string fieldName, double value)
		{
			if (!IsResourceConverterRatePath(fieldName) ||
				float.IsNaN((float)value) || float.IsInfinity((float)value) || Math.Abs(value) > float.MaxValue) return false;
			string[] path = fieldName.Substring(ResourceConverterRatePrefix.Length).Split(':');
			if (path.Length != 3 || !int.TryParse(path[0], out int formulaIndex) ||
				!int.TryParse(path[2], out int settingIndex) || !TryGetResourceConverterFormula(data, formulaIndex, out ResourceConverterFormulaDefinition formula)) return false;
			List<PartModuleResourceSetting>? settings = path[1] == "I" ? formula.InputResources : path[1] == "O" ? formula.OutputResources : null;
			if (settings == null || settingIndex < 0 || settingIndex >= settings.Count) return false;
			PartModuleResourceSetting setting = settings[settingIndex];
			setting.Rate = (float)value;
			settings[settingIndex] = setting;
			return true;
		}

		private static bool TryReadResourceConverterRate(object data, string fieldName, out double value)
		{
			value = 0.0;
			if (!IsResourceConverterRatePath(fieldName)) return false;
			string[] path = fieldName.Substring(ResourceConverterRatePrefix.Length).Split(':');
			if (path.Length != 3 || !int.TryParse(path[0], out int formulaIndex) ||
				!int.TryParse(path[2], out int settingIndex) || !TryGetResourceConverterFormula(data, formulaIndex, out ResourceConverterFormulaDefinition formula)) return false;
			List<PartModuleResourceSetting>? settings = path[1] == "I" ? formula.InputResources : path[1] == "O" ? formula.OutputResources : null;
			if (settings == null || settingIndex < 0 || settingIndex >= settings.Count) return false;
			value = settings[settingIndex].Rate;
			return true;
		}

		private static bool TryGetResourceConverterFormula(object data, int formulaIndex, out ResourceConverterFormulaDefinition formula)
		{
			formula = null!;
			if (data is Data_ResourceConverter converter && converter.FormulaDefinitions != null && formulaIndex >= 0 && formulaIndex < converter.FormulaDefinitions.Count)
			{
				formula = converter.FormulaDefinitions[formulaIndex];
				return formula != null;
			}
			if (data is Redux.Modules.Data_Mine mine && formulaIndex == 0 && mine.MiningFormulaDefinition != null)
			{
				formula = mine.MiningFormulaDefinition;
				return true;
			}
			return false;
		}

		private static object CloneModuleDataForScaling(object sourceData, List<Data_JunkyardScale.ModuleFieldBaseline> matching)
		{
			object clone = MemberwiseCloneMethod.Invoke(sourceData, null)!;
			if (!matching.Any(baseline => IsResourceConverterRatePath(baseline.FieldName))) return clone;
			if (sourceData is Data_ResourceConverter sourceConverter && clone is Data_ResourceConverter cloneConverter && sourceConverter.FormulaDefinitions != null)
			{
				List<ResourceConverterFormulaDefinition> formulas = new List<ResourceConverterFormulaDefinition>(sourceConverter.FormulaDefinitions.Count);
				foreach (ResourceConverterFormulaDefinition? sourceFormula in sourceConverter.FormulaDefinitions)
					formulas.Add(sourceFormula == null ? null! : CloneResourceConverterFormula(sourceFormula));
				cloneConverter.FormulaDefinitions = formulas;
			}
			else if (sourceData is Redux.Modules.Data_Mine sourceMine && clone is Redux.Modules.Data_Mine cloneMine && sourceMine.MiningFormulaDefinition != null)
			{
				cloneMine.MiningFormulaDefinition = CloneResourceConverterFormula(sourceMine.MiningFormulaDefinition);
			}
			return clone;
		}

		private static ResourceConverterFormulaDefinition CloneResourceConverterFormula(ResourceConverterFormulaDefinition sourceFormula)
		{
			ResourceConverterFormulaDefinition formula = (ResourceConverterFormulaDefinition)MemberwiseCloneMethod.Invoke(sourceFormula, null)!;
			formula.InputResources = sourceFormula.InputResources != null ? new List<PartModuleResourceSetting>(sourceFormula.InputResources) : null!;
			formula.OutputResources = sourceFormula.OutputResources != null ? new List<PartModuleResourceSetting>(sourceFormula.OutputResources) : null!;
			return formula;
		}

		internal static bool ApplyToRuntimeDataObject(ModuleData data, Data_JunkyardScale scaleData, float scale, bool enabled, Guid partId, string partName)
		{
			if (data == null || scaleData == null || !ScaleRules.IsValid(scale)) return false;
			CaptureRuntimeDataObject(data, scaleData, partId, partName);
			string dataType = data.GetType().FullName ?? data.GetType().Name;
			bool changed = false;
			foreach (Data_JunkyardScale.ModuleFieldBaseline baseline in scaleData.ModuleFieldBaselines)
			{
				if (!string.Equals(baseline.DataType, dataType, StringComparison.Ordinal)) continue;
				bool scaleRuleExists = TryGetRule(dataType, baseline.FieldName, out _);
				bool resourceConverterRate = IsResourceConverterRatePath(baseline.FieldName);
				if (resourceConverterRate)
				{
					double target = enabled ? baseline.Value * Math.Pow(scale, baseline.ScaleExponent) * baseline.ScaleMultiplier : baseline.Value;
					double current = 0.0;
					if (TryReadResourceConverterRate(data, baseline.FieldName, out current) &&
						Math.Abs(current - target) > Math.Max(0.000001, Math.Abs(target) * 0.000001) &&
						TrySetResourceConverterRate(data, baseline.FieldName, target)) changed = true;
					continue;
				}
				FieldInfo? field = data.GetType().GetField(baseline.FieldName, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
				if (field == null || !IsNumeric(field.FieldType)) continue;
				try
				{
						double target = enabled && scaleRuleExists
							? baseline.Value * Math.Pow(scale, baseline.ScaleExponent) * baseline.ScaleMultiplier
							: baseline.Value;
					double current = Convert.ToDouble(field.GetValue(data));
					if (Math.Abs(current - target) <= Math.Max(0.000001, Math.Abs(target) * 0.000001)) continue;
					field.SetValue(data, Convert.ChangeType(target, field.FieldType));
					changed = true;
				}
				catch { }
			}
			return changed;
		}

		internal static void CaptureRuntimeDataObject(ModuleData data, Data_JunkyardScale scaleData, Guid partId, string partName)
		{
			if (data == null || scaleData == null) return;
			if (scaleData.ModuleFieldBaselines == null) scaleData.ModuleFieldBaselines = new List<Data_JunkyardScale.ModuleFieldBaseline>();
			HashSet<string> existing = new HashSet<string>(scaleData.ModuleFieldBaselines.Select(b => b.DataType + "|" + b.FieldName), StringComparer.Ordinal);
			if (CaptureDataObject(data, scaleData.ModuleFieldBaselines, existing) <= 0) return;
			scaleData.ModuleFieldBaselineVersion = Math.Max(scaleData.ModuleFieldBaselineVersion, 1);
			FlightScalePersistence.Remember(partId, scaleData, partName);
		}

		internal static void RefreshResourceConverterRuntime(ModuleData data, PartComponentModule? module, string partName)
		{
			if (data is not Data_ResourceConverter || module is not PartComponentModule_ResourceConverter converterModule) return;
			try
			{
				ResourceConverterSimulationDataField?.SetValue(converterModule, data);
				ResourceConverterRefreshIngredientDataStructuresMethod?.Invoke(converterModule, null);
			}
			catch (Exception exception)
			{
				UnityEngine.Debug.LogWarning("[Junkyard Scaling] Could not refresh resource converter rates on " + partName + ": " + exception.GetBaseException().Message);
			}
		}

		internal static Data_ResourceConverter? GetSimulationResourceConverterData(PartComponentModule_ResourceConverter? module)
		{
			return module == null ? null : ResourceConverterSimulationDataField?.GetValue(module) as Data_ResourceConverter;
		}

		internal static Redux.Modules.Data_Mine? GetSimulationMineData(Redux.Modules.PartComponentModule_Mine? module)
		{
			return module == null ? null : MineSimulationDataField?.GetValue(module) as Redux.Modules.Data_Mine;
		}

		internal static void RefreshMineRuntime(Redux.Modules.Data_Mine data, PartComponentModule? module, string partName)
		{
			if (data == null || module is not Redux.Modules.PartComponentModule_Mine mineModule) return;
			try
			{
				MineSimulationDataField?.SetValue(mineModule, data);
				MineSetupIngredientDataStructuresMethod?.Invoke(mineModule, null);
				MineSetResourceRatesMethod?.Invoke(mineModule, null);
			}
			catch (Exception exception)
			{
				UnityEngine.Debug.LogWarning("[Junkyard Scaling] Could not refresh mine resource rates on " + partName + ": " + exception.GetBaseException().Message);
			}
		}

		internal static bool HasWheelModule(Data_JunkyardScale? scaleData)
		{
			return scaleData?.ModuleFieldBaselines?.Any(b => b.DataType.StartsWith("KSP.Modules.Data_Wheel", StringComparison.Ordinal)) == true;
		}

		internal static bool HasWheelModule(IEnumerable<SerializedPartModule>? modules)
		{
			if (modules == null) return false;
			foreach (SerializedPartModule module in modules)
			{
				if (module.ModuleData == null) continue;
				foreach (SerializedModuleData data in module.ModuleData)
				{
					string? typeName = data.DataObject?.GetType().FullName;
					if (typeName != null && typeName.StartsWith("KSP.Modules.Data_Wheel", StringComparison.Ordinal)) return true;
				}
			}
			return false;
		}

		internal static bool ApplyToSerializedModules(List<SerializedPartModule>? modules, Data_JunkyardScale scaleData, double scale, bool enabled)
		{
			if (modules == null || scaleData?.ModuleFieldBaselines == null || scaleData.ModuleFieldBaselines.Count == 0) return false;
			bool changed = false;
			for (int moduleIndex = 0; moduleIndex < modules.Count; moduleIndex++)
			{
				SerializedPartModule module = modules[moduleIndex];
				if (module.ModuleData == null) continue;
				List<SerializedModuleData> dataList = new List<SerializedModuleData>(module.ModuleData);
				bool moduleChanged = false;
				for (int i = 0; i < dataList.Count; i++)
				{
					object? sourceData = dataList[i].DataObject;
					if (sourceData == null) continue;
					string dataType = sourceData.GetType().FullName ?? sourceData.GetType().Name;
					List<Data_JunkyardScale.ModuleFieldBaseline> matching = scaleData.ModuleFieldBaselines.FindAll(b => string.Equals(b.DataType, dataType, StringComparison.Ordinal));
					if (matching.Count == 0) continue;
					object clonedData = CloneModuleDataForScaling(sourceData, matching);
					bool dataChanged = false;
					foreach (Data_JunkyardScale.ModuleFieldBaseline baseline in matching)
					{
						if (IsResourceConverterRatePath(baseline.FieldName))
						{
							double converterRate = enabled ? baseline.Value * Math.Pow(scale, baseline.ScaleExponent) * baseline.ScaleMultiplier : baseline.Value;
							if (TrySetResourceConverterRate(clonedData, baseline.FieldName, converterRate)) dataChanged = true;
							continue;
						}
						FieldInfo? field = clonedData.GetType().GetField(baseline.FieldName, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
						if (field == null || !IsNumeric(field.FieldType)) continue;
						try
						{
								double value = enabled && TryGetRule(dataType, baseline.FieldName, out _)
								? baseline.Value * Math.Pow(scale, baseline.ScaleExponent) * baseline.ScaleMultiplier
								: baseline.Value;
							field.SetValue(clonedData, Convert.ChangeType(value, field.FieldType));
							dataChanged = true;
						}
						catch { }
					}
					if (!dataChanged) continue;
					dataList[i] = SerializedModuleData.Snapshot(clonedData as ModuleData ?? (ModuleData)clonedData);
					moduleChanged = true;
				}
				if (moduleChanged)
				{
					module.ModuleData = dataList;
					modules[moduleIndex] = module;
					changed = true;
				}
			}
			return changed;
		}

		internal static bool ApplyToPartComponent(PartComponent? part, Data_JunkyardScale scaleData, bool enabled)
		{
			if (part == null) return false;
			if (scaleData.ModuleFieldBaselines == null) scaleData.ModuleFieldBaselines = new List<Data_JunkyardScale.ModuleFieldBaseline>();
			// Keep adding baselines when new module types gain scaling support. Older saves
			// may already have version 2 set from before resource-converter rates existed.
			int captured = Capture(part.PartData?.serializedPartModules, scaleData.ModuleFieldBaselines);
			captured += CaptureFromPartComponent(part, scaleData.ModuleFieldBaselines, out bool componentDataScanned);
			if (captured > 0 || componentDataScanned || part.PartData?.serializedPartModules != null)
			{
				scaleData.ModuleFieldBaselineVersion = Math.Max(scaleData.ModuleFieldBaselineVersion, 2);
				FlightScalePersistence.Remember(part.GlobalId.Guid, scaleData, part.PartName);
			}
			if (scaleData.ModuleFieldBaselines.Count == 0) return false;
			bool changed = false;
			bool transmitterChanged = false;
			EntityManager manager = scaleData.GetBoundManager();
			try
			{
				FieldInfo? modulesField = typeof(PartComponent).GetField("_modulesByType", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
				object? moduleMap = modulesField?.GetValue(part);
				if (!(moduleMap is System.Collections.IEnumerable modules)) return false;
				foreach (object item in modules)
				{
					if (ReadMember(item, "Value") is not PartComponentModule module) continue;
					object? moduleDataList = ReadMember(module, "DataModules");
					if (moduleDataList is not System.Collections.IEnumerable dataEntries) continue;
					foreach (object dataEntry in dataEntries)
					{
						ModuleData? data = dataEntry as ModuleData ?? ReadMember(dataEntry, "Value") as ModuleData;
						if (data == null) continue;
						string dataType = data.GetType().FullName ?? data.GetType().Name;
						List<Data_JunkyardScale.ModuleFieldBaseline> matching = scaleData.ModuleFieldBaselines.FindAll(b => string.Equals(b.DataType, dataType, StringComparison.Ordinal));
						if (matching.Count == 0) continue;
						bool dataChanged = false;
						foreach (Data_JunkyardScale.ModuleFieldBaseline baseline in matching)
						{
							if (IsResourceConverterRatePath(baseline.FieldName))
							{
								double converterRate = enabled ? baseline.Value * Math.Pow(scaleData.Scale, baseline.ScaleExponent) * baseline.ScaleMultiplier : baseline.Value;
								if (TrySetResourceConverterRate(data, baseline.FieldName, converterRate)) dataChanged = true;
								continue;
							}
							FieldInfo? field = data.GetType().GetField(baseline.FieldName, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
							if (field == null || !IsNumeric(field.FieldType)) continue;
							try
							{
									double value = enabled && TryGetRule(dataType, baseline.FieldName, out _)
									? baseline.Value * Math.Pow(scaleData.Scale, baseline.ScaleExponent) * baseline.ScaleMultiplier
									: baseline.Value;
								field.SetValue(data, Convert.ChangeType(value, field.FieldType));
								dataChanged = true;
							}
							catch { }
						}
						if (!dataChanged) continue;
						changed = true;
						if (dataType == "KSP.Modules.Data_Transmitter") transmitterChanged = true;
						if (manager.Exists(module.ModuleEntity)) Module_JunkyardScale.BindAndNotifyScaledModuleData(manager, data, module.ModuleEntity, part.PartName + " (" + dataType + ")");
						if (data is Data_ResourceConverter && module is PartComponentModule_ResourceConverter resourceConverterModule)
						{
							// The live converter snapshots formula rates into ingredient/product
							// lists on start. Refresh those lists so its next fixed update submits
							// requests using the scaled rates.
							RefreshResourceConverterRuntime(data, resourceConverterModule, part.PartName);
						}
						else if (data is Redux.Modules.Data_Mine mineData && module is Redux.Modules.PartComponentModule_Mine mineModule)
						{
							RefreshMineRuntime(mineData, mineModule, part.PartName);
						}
					}
				}
			}
			catch (Exception exception)
			{
				UnityEngine.Debug.LogWarning("[Junkyard Scaling] Could not apply SDK module scaling to " + part.PartName + ": " + exception.GetBaseException().Message);
			}
			if (changed && scaleData.ModuleFieldBaselineVersion >= 1) FlightScalePersistence.Remember(part.GlobalId.Guid, scaleData, part.PartName);
			if (transmitterChanged) RefreshTelemetry(part);
			return changed;
		}

		private static object? ReadMember(object instance, string name)
		{
			Type type = instance.GetType();
			PropertyInfo? property = type.GetProperty(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
			if (property != null) return property.GetValue(instance);
			FieldInfo? field = type.GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
			return field?.GetValue(instance);
		}

		private static void RefreshTelemetry(PartComponent part)
		{
			try
			{
				object? owner = ReadMember(part, "PartOwner");
				object? simulationObject = owner != null ? ReadMember(owner, "SimulationObject") : null;
				object? telemetry = simulationObject != null ? ReadMember(simulationObject, "Telemetry") : null;
				if (telemetry == null) return;
				foreach (string methodName in new[] { "OnPartsChanged", "RefreshCommNetNode" })
				{
					MethodInfo? method = telemetry.GetType().GetMethod(methodName, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null, Type.EmptyTypes, null);
					if (method == null) continue;
					method.Invoke(telemetry, null);
				}
			}
			catch (Exception exception)
			{
				UnityEngine.Debug.LogWarning("[Junkyard Scaling] Could not refresh communications telemetry: " + exception.GetBaseException().Message);
			}
		}

		private static bool IsNumeric(Type type)
		{
			return type == typeof(float) || type == typeof(double) || type == typeof(int) || type == typeof(long) || type == typeof(short);
		}
	}
	internal static class AerodynamicScaleCache
	{
		private sealed class State
		{
			internal float AreaMultiplier = 1f;
		}

		private static readonly ConditionalWeakTable<Component, State> States = new ConditionalWeakTable<Component, State>();

		internal static bool TryGetAreaMultiplier(Component surface, out float multiplier)
		{
			multiplier = 1f;
			if (surface == null) return false;
			if (States.TryGetValue(surface, out State cached))
			{
				multiplier = cached.AreaMultiplier;
				return true;
			}

			Module_JunkyardScale? scaleModule = surface.GetComponent<Module_JunkyardScale>();
			if (scaleModule == null)
			{
				if (surface is Module_LiftingSurface liftingSurface && liftingSurface.part != null)
					scaleModule = liftingSurface.part.GetModule<Module_JunkyardScale>();
				else if (surface is Module_ControlSurface controlSurface && controlSurface.part != null)
					scaleModule = controlSurface.part.GetModule<Module_JunkyardScale>();
			}
			if (scaleModule == null) return false;

			Data_JunkyardScale data = scaleModule.ScaleData;
			float scale = data != null && data.GetScalePartProperties() && ScaleRules.IsValid(data.Scale) ? data.Scale : 1f;
			State state = new State
			{
				AreaMultiplier = Math.Abs(scale - 1f) > 0.001f ? (float)new ScaleRules(scale).Area : 1f
			};
			States.Add(surface, state);
			multiplier = state.AreaMultiplier;
			return true;
		}
	}

	[HarmonyPatch(typeof(Module_LiftingSurface), "CalculateLiftDragForces")]
	internal static class ScaleAerodynamicLiftPatch
	{
		private static void Postfix(Module_LiftingSurface __instance, ref Data_LiftingSurface.LiftForce __5)
		{
			try
			{
				if (!AerodynamicScaleCache.TryGetAreaMultiplier(__instance, out float areaMultiplier) || Math.Abs(areaMultiplier - 1f) <= 0.001f) return;
				// Aerodynamic force follows lifting area (length squared), not part volume.
				__5.RelativeForce = __5.RelativeForce * areaMultiplier;
			}
			catch (Exception exception)
			{
				ScalingLog.Debug("[Junkyard Scaling] Could not apply scaled aerodynamic lift: " + exception.GetBaseException().Message);
			}
		}
	}
	[HarmonyPatch(typeof(Module_ControlSurface), "GetPotentialLift")]
	internal static class ScaleControlSurfaceAuthorityPatch
	{
		private static void Postfix(Module_ControlSurface __instance, ref Vector3 __result)
		{
			try
			{
				if (!AerodynamicScaleCache.TryGetAreaMultiplier(__instance, out float areaMultiplier) || Math.Abs(areaMultiplier - 1f) <= 0.001f) return;
				// Redux's control-authority query uses cached CtrlSurfaceArea. Scale its
				// returned aerodynamic force by the same area factor as the live force path.
				__result *= areaMultiplier;
			}
			catch (Exception exception)
			{
				ScalingLog.Debug("[Junkyard Scaling] Could not apply scaled control-surface authority: " + exception.GetBaseException().Message);
			}
		}
	}
	internal sealed class EditorResourceScale
	{
		private readonly Dictionary<ResourceDefinitionID, double> capacities = new Dictionary<ResourceDefinitionID, double>();

		public EditorResourceScale(ResourceContainer container, double currentScale)
		{
			double volume = new ScaleRules(currentScale).Volume;
			ICollection<ResourceDefinitionID> containedResources = new List<ResourceDefinitionID>();
			container.GetAllResourcesContained(ref containedResources, clear: false);
			foreach (ResourceDefinitionID item in containedResources)
			{
				capacities[item] = container.GetResourceCapacityUnits(item) / volume;
			}
		}

		public void Apply(IResourceContainer container, double scale)
		{
			double volume = new ScaleRules(scale).Volume;
			foreach (KeyValuePair<ResourceDefinitionID, double> capacity in capacities)
			{
				double num = Math.Max(0.0, Math.Min(1.0, container.GetResourceFillRatio(capacity.Key)));
				double num2 = capacity.Value * volume;
				container.SetResourceCapacity(capacity.Key, num2);
				container.SetResourceStoredUnits(capacity.Key, num2 * num);
			}
		}
	}
	internal static class FlightScalePersistence
	{
		[Serializable]
		public sealed class FlightScaleRecord
		{
			public string PartName = "";
			public float Scale = 1f;
			public float VisualScale = 1f;
			public int VisualScaleVersion;
			public float DetachedWorldScale;
			public double OriginalDryMass;
			public float BaseDimensionMeters;
			public int BaseDimensionVersion;
			public bool ScalePartProperties = true;
			public int ScalePartPropertiesVersion;
			public int EngineThrustBaselineVersion;
			public string[] EngineThrustModeIds = Array.Empty<string>();
			public float[] EngineMinThrustBaseline = Array.Empty<float>();
			public float[] EngineMaxThrustBaseline = Array.Empty<float>();
			public int EngineFuelFlowBaselineVersion;
			public float EngineMinFuelFlowBaseline;
			public float EngineMaxFuelFlowBaseline;
			public int StructuralBaselineVersion;
			public float CrashToleranceBaseline;
			public double BreakingForceBaseline;
			public double BreakingTorqueBaseline;
			public int DecouplerImpulseBaselineVersion;
			public float DecouplerEjectionForceBaseline;
			public float DecouplerImpulseBaseline;
			public int SolarPanelEfficiencyBaselineVersion;
			public float SolarPanelEfficiencyBaseline;
			public int ModuleFieldBaselineVersion;
			public Data_JunkyardScale.ModuleFieldBaseline[] ModuleFieldBaselines = Array.Empty<Data_JunkyardScale.ModuleFieldBaseline>();
			public Data_JunkyardScale.ResourceBaseline[] Resources = Array.Empty<Data_JunkyardScale.ResourceBaseline>();
			public Data_JunkyardScale.NodeBaseline[] Nodes = Array.Empty<Data_JunkyardScale.NodeBaseline>();
			public int NodeBaselineVersion;
			public bool HasSavedAttachmentOffset;
			public bool SavedAttachmentOffsetUsesNode;
			public Vector3 SavedAttachmentOffset;

			internal static FlightScaleRecord From(Data_JunkyardScale data, string partName = "")
			{
				return new FlightScaleRecord
				{
					PartName = partName ?? "",
					Scale = data.Scale,
					VisualScale = data.VisualScale,
					VisualScaleVersion = data.VisualScaleVersion,
					DetachedWorldScale = data.DetachedWorldScale,
					OriginalDryMass = data.OriginalDryMass,
					BaseDimensionMeters = data.BaseDimensionMeters,
					BaseDimensionVersion = data.BaseDimensionVersion,
					ScalePartProperties = data.ScalePartProperties,
					ScalePartPropertiesVersion = data.ScalePartPropertiesVersion,
					EngineThrustBaselineVersion = data.EngineThrustBaselineVersion,
					EngineThrustModeIds = data.EngineThrustModeIds != null ? (string[])data.EngineThrustModeIds.Clone() : Array.Empty<string>(),
					EngineMinThrustBaseline = data.EngineMinThrustBaseline != null ? (float[])data.EngineMinThrustBaseline.Clone() : Array.Empty<float>(),
					EngineMaxThrustBaseline = data.EngineMaxThrustBaseline != null ? (float[])data.EngineMaxThrustBaseline.Clone() : Array.Empty<float>(),
					EngineFuelFlowBaselineVersion = data.EngineFuelFlowBaselineVersion,
					EngineMinFuelFlowBaseline = data.EngineMinFuelFlowBaseline,
					EngineMaxFuelFlowBaseline = data.EngineMaxFuelFlowBaseline,
					StructuralBaselineVersion = data.StructuralBaselineVersion,
					CrashToleranceBaseline = data.CrashToleranceBaseline,
					BreakingForceBaseline = data.BreakingForceBaseline,
					BreakingTorqueBaseline = data.BreakingTorqueBaseline,
					DecouplerImpulseBaselineVersion = data.DecouplerImpulseBaselineVersion,
					DecouplerEjectionForceBaseline = data.DecouplerEjectionForceBaseline,
					DecouplerImpulseBaseline = data.DecouplerImpulseBaseline,
					SolarPanelEfficiencyBaselineVersion = data.SolarPanelEfficiencyBaselineVersion,
					SolarPanelEfficiencyBaseline = data.SolarPanelEfficiencyBaseline,
					ModuleFieldBaselineVersion = data.ModuleFieldBaselineVersion,
					ModuleFieldBaselines = data.ModuleFieldBaselines?.ConvertAll(CloneModuleFieldBaseline).ToArray() ?? Array.Empty<Data_JunkyardScale.ModuleFieldBaseline>(),
					Resources = data.Resources?.ConvertAll(r => new Data_JunkyardScale.ResourceBaseline { Name = r.Name, Capacity = r.Capacity }).ToArray() ?? Array.Empty<Data_JunkyardScale.ResourceBaseline>(),
					Nodes = data.Nodes?.ConvertAll(n => new Data_JunkyardScale.NodeBaseline { Tag = n.Tag, Position = n.Position }).ToArray() ?? Array.Empty<Data_JunkyardScale.NodeBaseline>(),
					NodeBaselineVersion = data.NodeBaselineVersion,
					HasSavedAttachmentOffset = data.HasSavedAttachmentOffset,
					SavedAttachmentOffsetUsesNode = data.SavedAttachmentOffsetUsesNode,
					SavedAttachmentOffset = data.SavedAttachmentOffset
				};
			}

			internal Data_JunkyardScale ToData()
			{
				Data_JunkyardScale data = new Data_JunkyardScale
				{
					Scale = Scale,
					VisualScale = VisualScale,
					VisualScaleVersion = VisualScaleVersion,
					DetachedWorldScale = DetachedWorldScale,
					OriginalDryMass = OriginalDryMass,
					BaseDimensionMeters = BaseDimensionMeters,
					BaseDimensionVersion = BaseDimensionVersion,
					ScalePartProperties = ScalePartProperties,
					ScalePartPropertiesVersion = ScalePartPropertiesVersion,
					EngineThrustBaselineVersion = EngineThrustBaselineVersion,
					EngineThrustModeIds = EngineThrustModeIds ?? Array.Empty<string>(),
					EngineMinThrustBaseline = EngineMinThrustBaseline ?? Array.Empty<float>(),
					EngineMaxThrustBaseline = EngineMaxThrustBaseline ?? Array.Empty<float>(),
					EngineFuelFlowBaselineVersion = EngineFuelFlowBaselineVersion,
					EngineMinFuelFlowBaseline = EngineMinFuelFlowBaseline,
					EngineMaxFuelFlowBaseline = EngineMaxFuelFlowBaseline,
					StructuralBaselineVersion = StructuralBaselineVersion,
					CrashToleranceBaseline = CrashToleranceBaseline,
					BreakingForceBaseline = BreakingForceBaseline,
					BreakingTorqueBaseline = BreakingTorqueBaseline,
					DecouplerImpulseBaselineVersion = DecouplerImpulseBaselineVersion,
					DecouplerEjectionForceBaseline = DecouplerEjectionForceBaseline,
					DecouplerImpulseBaseline = DecouplerImpulseBaseline,
					SolarPanelEfficiencyBaselineVersion = SolarPanelEfficiencyBaselineVersion,
					SolarPanelEfficiencyBaseline = SolarPanelEfficiencyBaseline,
					ModuleFieldBaselineVersion = ModuleFieldBaselineVersion,
					ModuleFieldBaselines = new List<Data_JunkyardScale.ModuleFieldBaseline>(),
					Resources = new List<Data_JunkyardScale.ResourceBaseline>(),
					Nodes = new List<Data_JunkyardScale.NodeBaseline>(),
					NodeBaselineVersion = NodeBaselineVersion,
					HasSavedAttachmentOffset = HasSavedAttachmentOffset,
					SavedAttachmentOffsetUsesNode = SavedAttachmentOffsetUsesNode,
					SavedAttachmentOffset = SavedAttachmentOffset
				};
				if (Resources != null) data.Resources.AddRange(Resources);
				if (Nodes != null) data.Nodes.AddRange(Nodes);
				if (ModuleFieldBaselines != null) data.ModuleFieldBaselines.AddRange(ModuleFieldBaselines.Select(CloneModuleFieldBaseline));
				return data;
			}

			private static Data_JunkyardScale.ModuleFieldBaseline CloneModuleFieldBaseline(Data_JunkyardScale.ModuleFieldBaseline b)
			{
				return new Data_JunkyardScale.ModuleFieldBaseline
				{
					DataType = b.DataType,
					FieldName = b.FieldName,
					Value = b.Value,
					ScaleExponent = b.ScaleExponent,
					ScaleMultiplier = b.ScaleMultiplier
				};
			}
		}

		private const string KeyPrefix = "JunkyardScaling.FlightPartScale.";
		private const string StateKeyPrefix = "JunkyardScaling.FlightPartState.v2.";
		private static bool dirty;
		private static int pendingChanges;

		internal static void Remember(Guid id, Data_JunkyardScale data, string partName)
		{
			if (id == Guid.Empty || data == null || !ScaleRules.IsValid(data.Scale)) return;
			ScalingCameraZoom.UpdatePartScale(id, data.Scale, data.BaseDimensionMeters * data.Scale);
			string key = KeyPrefix + id.ToString("N");
			string stateKey = StateKeyPrefix + id.ToString("N");
			if (Math.Abs(data.Scale - 1f) <= 0.001f)
			{
				if (PlayerPrefs.HasKey(key) || PlayerPrefs.HasKey(stateKey))
				{
					PlayerPrefs.DeleteKey(key);
					PlayerPrefs.DeleteKey(stateKey);
					dirty = true;
					pendingChanges++;
				}
				return;
			}
			FlightScaleRecord record = FlightScaleRecord.From(data, partName);
			string json = JsonUtility.ToJson(record);
			if (PlayerPrefs.HasKey(stateKey) && PlayerPrefs.GetString(stateKey, string.Empty) == json) return;
			PlayerPrefs.SetString(stateKey, json);
			PlayerPrefs.SetFloat(key, data.Scale);
			dirty = true;
			pendingChanges++;
		}

		internal static bool TryGetState(Guid id, string partName, out Data_JunkyardScale data)
		{
			data = null!;
			if (id == Guid.Empty) return false;
			string key = StateKeyPrefix + id.ToString("N");
			if (!PlayerPrefs.HasKey(key)) return false;
			try
			{
				FlightScaleRecord? record = JsonUtility.FromJson<FlightScaleRecord>(PlayerPrefs.GetString(key, string.Empty));
				if (record == null || string.IsNullOrEmpty(partName) ||
					!string.Equals(record.PartName, partName, StringComparison.Ordinal) ||
					!ScaleRules.IsValid(record.Scale) || Math.Abs(record.Scale - 1f) <= 0.001f) return false;
				data = record.ToData();
				ScalingCameraZoom.UpdatePartScale(id, data.Scale, data.BaseDimensionMeters * data.Scale);
				return true;
			}
			catch (Exception ex)
			{
				UnityEngine.Debug.LogWarning("[Junkyard Scaling] Could not read persistent flight state: " + ex.Message);
				return false;
			}
		}

		internal static bool TryGet(Guid id, out float scale)
		{
			scale = 1f;
			if (id == Guid.Empty) return false;
			string key = KeyPrefix + id.ToString("N");
			if (!PlayerPrefs.HasKey(key)) return false;
			scale = PlayerPrefs.GetFloat(key, 1f);
			return ScaleRules.IsValid(scale) && Math.Abs(scale - 1f) > 0.001f;
		}

		internal static void Flush()
		{
			if (!dirty) return;
			try
			{
				PlayerPrefs.Save();
				ScalingLog.Debug("[Junkyard Scaling] Persisted flight part states entries=" + pendingChanges);
				dirty = false;
				pendingChanges = 0;
			}
			catch (Exception ex)
			{
				UnityEngine.Debug.LogWarning("[Junkyard Scaling] Could not persist flight part scales: " + ex.Message);
			}
		}
	}
	internal static class FlightScaleBridge
	{
		private sealed class Snapshot
		{
			internal readonly string PartName;

			internal readonly float Scale;

			internal readonly bool ScalePartProperties;

			internal readonly Data_JunkyardScale Properties;

			internal readonly List<(string Name, double Capacity)> Resources = new List<(string, double)>();

			internal Snapshot(Data_JunkyardScale data, string partName)
			{
				PartName = partName ?? string.Empty;
				Scale = data.Scale;
				ScalePartProperties = data.GetScalePartProperties();
				Properties = FlightScalePersistence.FlightScaleRecord.From(data, PartName).ToData();
				if (data.Resources == null)
				{
					return;
				}
				foreach (Data_JunkyardScale.ResourceBaseline resource in data.Resources)
				{
					Resources.Add((resource.Name, resource.Capacity));
				}
			}
		}

		private sealed class Applied
		{
			internal bool StructuralApplied;

			internal bool EngineApplied;

			internal bool SolarPanelApplied;

			internal bool MassApplied;

			internal bool ResourcesApplied;

			internal bool UnitScaleConfirmed;

			internal readonly HashSet<string> ResourceStoredUnitsRestored = new HashSet<string>(StringComparer.Ordinal);

			internal readonly HashSet<string> ResourceCapacityFailures = new HashSet<string>(StringComparer.Ordinal);

			internal bool NodeDefinitionsApplied;

			internal float ViewEngineScale = float.NaN;
		}

		private sealed class JointStructuralInfo
		{
			internal double BaselineForce;
			internal double BaselineTorque;
			internal double Scale = 1.0;
			internal bool IsWheel;
		}

		private sealed class FlightThrottleParticleScale
		{
			internal float Scale = 1f;
			internal string PartName = "";
			internal bool HasStartSizeBaseline;
			internal bool HasStartSpeedBaseline;
			internal ParticleSystem.MinMaxCurve StartSizeBaseline;
			internal ParticleSystem.MinMaxCurve StartSpeedBaseline;
			internal bool Logged;
		}

		private sealed class FlightVolumetricPlumeScale
		{
			internal readonly Dictionary<string, object> BaselineProfiles = new Dictionary<string, object>(StringComparer.Ordinal);
			internal readonly HashSet<string> LoggedProfileKeys = new HashSet<string>(StringComparer.Ordinal);
			internal bool WarningLogged;
		}

		private sealed class ViewRcsState
		{
			internal bool HasBaseMaxFuelFlow;
			internal double BaseMaxFuelFlow;
		}

		private sealed class DragCubeScaleBaseline
		{
			internal string Name = "";
			internal float[] Area = Array.Empty<float>();
			internal float[] Depth = Array.Empty<float>();
			internal Vector3 Center;
			internal Vector3 Size;
		}

		private sealed class ParachuteDragScaleState
		{
			internal readonly List<DragCubeScaleBaseline> Cubes = new List<DragCubeScaleBaseline>();
			internal bool HasBaseline;
			internal float AppliedScale = float.NaN;
		}

		private static readonly Dictionary<Guid, Snapshot> Launches = new Dictionary<Guid, Snapshot>();

		private static readonly ConditionalWeakTable<PartComponent, Applied> Restored = new ConditionalWeakTable<PartComponent, Applied>();

		private static readonly ConditionalWeakTable<PartComponent, JointStructuralInfo> JointStructuralInfoCache = new ConditionalWeakTable<PartComponent, JointStructuralInfo>();

		private static readonly ConditionalWeakTable<Module_Engine, Applied> ViewEngineRestored = new ConditionalWeakTable<Module_Engine, Applied>();

		private static readonly ConditionalWeakTable<Data_Drag, ParachuteDragScaleState> ParachuteDragScales = new ConditionalWeakTable<Data_Drag, ParachuteDragScaleState>();

		private static readonly FieldInfo? PartAttachNodesByIdField = typeof(PartComponent).GetField("attachNodesByID", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);

		private static readonly PropertyInfo? PartComponentPartDataProperty = typeof(PartComponent).GetProperty("PartData", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);

		private static readonly MethodInfo PartDataMemberwiseCloneMethod = typeof(object).GetMethod("MemberwiseClone", BindingFlags.Instance | BindingFlags.NonPublic)!;

		private static readonly Type? ThrottleVFXManagerType = typeof(Module_Engine).Assembly.GetType("KSP.VFX.ThrottleVFXManager");

		private static readonly FieldInfo? ThrottleVFXEngineDataField = ThrottleVFXManagerType?.GetField("_engineData", BindingFlags.Instance | BindingFlags.NonPublic);

		private static readonly FieldInfo? ThrottleVFXEngineModuleField = ThrottleVFXManagerType?.GetField("_engineModule", BindingFlags.Instance | BindingFlags.NonPublic);

		private static readonly FieldInfo? ThrottleVFXPartField = ThrottleVFXManagerType?.GetField("_thisPart", BindingFlags.Instance | BindingFlags.NonPublic);

		private static readonly Type? ThrottleParticleSystemDataType = typeof(Module_Engine).Assembly.GetType("KSP.VFX.ThrottleParticleSystemData");

		private static readonly Type? VolumetricPlumeSourceType = typeof(Module_Engine).Assembly.GetType("Redux.VFX.Plume.Volumetric.VolumetricPlumeSource");

		private static readonly Type? VolumetricPlumeProfileType = typeof(Module_Engine).Assembly.GetType("Redux.VFX.Plume.Volumetric.VolumetricPlumeProfile");

		private static readonly FieldInfo? VolumetricPlumeOwnerPartField = VolumetricPlumeSourceType?.GetField("_part", BindingFlags.Instance | BindingFlags.NonPublic);

		private static readonly FieldInfo? VolumetricPlumeProfileField = VolumetricPlumeSourceType?.GetField("_profile", BindingFlags.Instance | BindingFlags.NonPublic);

		private static readonly FieldInfo? VolumetricPlumeEngineTypeField = VolumetricPlumeSourceType?.GetField("_engineType", BindingFlags.Instance | BindingFlags.NonPublic);

		private static readonly FieldInfo? VolumetricPlumePartNameField = VolumetricPlumeSourceType?.GetField("_partName", BindingFlags.Instance | BindingFlags.NonPublic);

		private static readonly FieldInfo? VolumetricProfileNozzleRadiusField = VolumetricPlumeProfileType?.GetField("NozzleRadius", BindingFlags.Instance | BindingFlags.Public);

		private static readonly FieldInfo? VolumetricProfileLengthScaleField = VolumetricPlumeProfileType?.GetField("LengthScale", BindingFlags.Instance | BindingFlags.Public);

		private static readonly MethodInfo? VolumetricProfileCloneMethod = VolumetricPlumeProfileType?.GetMethod("Clone", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null, Type.EmptyTypes, null);

		private static readonly PropertyInfo? VolumetricMeasuredNozzleRadiusProperty = VolumetricPlumeSourceType?.GetProperty("MeasuredNozzleRadius", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);

		private static readonly FieldInfo? ThrottleParticleControlSizeField = ThrottleParticleSystemDataType?.GetField("controlSize", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);

		private static readonly FieldInfo? ThrottleParticleControlSpeedField = ThrottleParticleSystemDataType?.GetField("controlSpeed", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);

		private static readonly ConditionalWeakTable<Component, FlightThrottleParticleScale> FlightThrottleParticleScales = new ConditionalWeakTable<Component, FlightThrottleParticleScale>();

		private static readonly ConditionalWeakTable<Component, FlightVolumetricPlumeScale> FlightVolumetricPlumeScales = new ConditionalWeakTable<Component, FlightVolumetricPlumeScale>();

		private static readonly ConditionalWeakTable<Module_RCS, ViewRcsState> ViewRcsStates = new ConditionalWeakTable<Module_RCS, ViewRcsState>();

		private static readonly FieldInfo? RcsMaxFuelFlowField = typeof(Module_RCS).GetField("maxFuelFlow", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);

		private static readonly FieldInfo? RcsDataField = typeof(Module_RCS).GetField("dataRCS", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);

		private static readonly FieldInfo? ParachuteDataField = typeof(Module_Parachute).GetField("dataParachute", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);

		private static readonly FieldInfo? ParachuteDragField = typeof(Module_Parachute).GetField("_dataDrag", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);

		private static readonly FieldInfo? ReactionWheelDataField = typeof(Module_ReactionWheel).GetField("dataReactionWheel", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);

		private static readonly FieldInfo? DockingNodeDataField = typeof(Module_DockingNode).GetField("_dataDockingNode", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);

		private static readonly FieldInfo? WheelSuspensionDataField = typeof(Module_WheelSuspension).GetField("dataWheelsuspension", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);

		private static readonly FieldInfo? DragCubeAreaField = typeof(DragCube).GetField("area", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);

		private static readonly FieldInfo? DragCubeDepthField = typeof(DragCube).GetField("depth", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);

		private static readonly FieldInfo? ResourceIntakeDataField = typeof(Module_ResourceIntake).GetField("dataResourceIntake", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);

		internal static void Remember(Guid id, Data_JunkyardScale data, string partName)
		{
			if (!(id == Guid.Empty))
			{
				if (Launches.Count > 8192)
				{
					Launches.Clear();
				}
				Launches[id] = new Snapshot(data, partName);
				FlightScalePersistence.Remember(id, data, partName);
			}
		}

		internal static void Forget(Guid id)
		{
			if (id != Guid.Empty) Launches.Remove(id);
		}

		internal static void InvalidateJointStructuralInfo(PartComponent? part)
		{
			if (part != null) JointStructuralInfoCache.Remove(part);
		}

		internal static void ClearTransientState()
		{
			int snapshotCount = Launches.Count;
			Launches.Clear();
			SavedAttachmentOffsetRestorePatch.ClearPending();
			if (snapshotCount > 0)
				ScalingLog.Debug("[Junkyard Scaling] Cleared transient flight snapshots count=" + snapshotCount);
		}

		private static bool TryGetSnapshot(PartComponent part, out Snapshot snapshot)
		{
			snapshot = null!;
			if (part == null) return false;
			if (part.TryGetModule(typeof(PartComponentModule_JunkyardScale), out var foundModule) &&
				foundModule?.DataModules != null &&
				foundModule.DataModules.TryGetValue(typeof(Data_JunkyardScale), out var moduleData) &&
				moduleData is Data_JunkyardScale liveData && ScaleRules.IsValid(liveData.Scale))
			{
				snapshot = new Snapshot(liveData, part.PartName);
				return true;
			}
			if (Launches.TryGetValue(part.GlobalId.Guid, out snapshot))
			{
				if (string.Equals(snapshot.PartName, part.PartName, StringComparison.Ordinal)) return true;
				// Part GUIDs can be reused between loaded craft. Never let a cached scale
				// snapshot for another part name affect this untouched part.
				Launches.Remove(part.GlobalId.Guid);
			}
			if (!FlightScalePersistence.TryGetState(part.GlobalId.Guid, part.PartName, out Data_JunkyardScale savedData)) return false;
			snapshot = new Snapshot(savedData, part.PartName);
			Launches[part.GlobalId.Guid] = snapshot;
			return true;
		}

		private static Applied GetAppliedState(PartComponent part)
		{
			if (!Restored.TryGetValue(part, out Applied applied))
			{
				applied = new Applied();
				Restored.Add(part, applied);
			}
			return applied;
		}

		internal static bool IsFlightMassApplied(PartComponent? part)
		{
			if (part == null) return true;
			if (Restored.TryGetValue(part, out Applied applied) && applied.MassApplied) return true;
			if (part.TryGetModule(typeof(PartComponentModule_JunkyardScale), out var foundModule) && foundModule != null)
			{
				try
				{
					if (foundModule.DataModules == null || !foundModule.DataModules.TryGetValue(typeof(Data_JunkyardScale), out var dataValue) || dataValue is not Data_JunkyardScale data)
					{
						return false;
					}
					if (!ScaleRules.IsValid(data.Scale) || double.IsNaN(data.OriginalDryMass) || double.IsInfinity(data.OriginalDryMass) || data.OriginalDryMass < 0.0)
					{
						return true;
					}
					EntityManager manager = data.GetBoundManager();
					Entity entity = data.Entity;
					if (!manager.Exists(entity) || !manager.HasComponent<MassModifierData>(entity)) return false;
					double volume = data.GetScalePartProperties() ? new ScaleRules(data.Scale).Volume : 1.0;
					double expected = data.GetScalePartProperties() ? data.OriginalDryMass * (volume - 1.0) : 0.0;
					double actual = manager.GetComponentData<MassModifierData>(entity).Value;
					return !double.IsNaN(actual) && !double.IsInfinity(actual) && Math.Abs(actual - expected) <= Math.Max(0.001, Math.Abs(expected) * 0.001);
				}
				catch
				{
					return false;
				}
			}
			return !FlightScalePersistence.TryGetState(part.GlobalId.Guid, part.PartName, out _);
		}

		internal static bool AreFlightResourcesApplied(PartComponent? part)
		{
			if (part == null) return true;
			if (Restored.TryGetValue(part, out Applied applied) && applied.ResourcesApplied) return true;
			if (TryGetSnapshot(part, out Snapshot snapshot))
			{
				return snapshot.Resources.Count == 0 && (!snapshot.ScalePartProperties || !HasResourceDefinitions(part));
			}
			if (!FlightScalePersistence.TryGetState(part.GlobalId.Guid, part.PartName, out Data_JunkyardScale data)) return true;
			return (data.Resources == null || data.Resources.Count == 0) && (!data.GetScalePartProperties() || !HasResourceDefinitions(part));
		}

		private static bool HasResourceDefinitions(PartComponent part)
		{
			List<ContainedResourceDefinition> definitions = part.PartData?.resourceContainers;
			if (definitions == null) return false;
			foreach (ContainedResourceDefinition definition in definitions)
			{
				if (definition != null && !string.IsNullOrEmpty(definition.name)) return true;
			}
			return false;
		}

		private static bool RecoverResourceBaselines(PartComponent part, Data_JunkyardScale data)
		{
			if (part == null || data == null) return false;
			if (data.Resources == null) data.Resources = new List<Data_JunkyardScale.ResourceBaseline>();
			HashSet<string> knownNames = new HashSet<string>(data.Resources.Where(resource => resource != null && !string.IsNullOrEmpty(resource.Name)).Select(resource => resource.Name), StringComparer.Ordinal);
			List<string> recoveredNames = new List<string>();
			List<ContainedResourceDefinition> definitions = part.PartData?.resourceContainers;
			if (definitions != null)
			{
				foreach (ContainedResourceDefinition definition in definitions)
				{
					if (definition == null || string.IsNullOrEmpty(definition.name) || double.IsNaN(definition.capacityUnits) || double.IsInfinity(definition.capacityUnits) || definition.capacityUnits < 0.0 || !knownNames.Add(definition.name)) continue;
					data.Resources.Add(new Data_JunkyardScale.ResourceBaseline { Name = definition.name, Capacity = definition.capacityUnits });
					recoveredNames.Add(definition.name + " (part definition)");
				}
			}
			ResourceContainer container = part.PartResourceContainer;
			ResourceDefinitionDatabase database = GameManager.Instance?.Game?.ResourceDefinitionDatabase;
			if (container != null && database != null)
			{
				foreach (ResourceDefinitionID id in container)
				{
					if (!database.IsValidResourceID(id)) continue;
					string name = database.GetResourceNameFromID(id);
					double capacity = container.GetResourceCapacityUnits(id);
					if (string.IsNullOrEmpty(name) || double.IsNaN(capacity) || double.IsInfinity(capacity) || capacity < 0.0 || !knownNames.Add(name)) continue;
					data.Resources.Add(new Data_JunkyardScale.ResourceBaseline { Name = name, Capacity = capacity });
					recoveredNames.Add(name + " (live container)");
				}
			}
			if (recoveredNames.Count == 0) return false;
			ScalingLog.Debug("[Junkyard Scaling] Recovered resource baselines part=" + part.PartName + " entries=" + string.Join(", ", recoveredNames));
			return true;
		}

		internal static void PrepareFlightAttachmentNodes(PartComponent part)
		{
			if (part == null || !TryGetSnapshot(part, out Snapshot snapshot)) return;
			ApplyFlightAttachmentNodes(part, snapshot, GetAppliedState(part));
		}

		private static void ApplyFlightAttachmentNodes(PartComponent part, Snapshot snapshot, Applied applied)
		{
			if (applied.NodeDefinitionsApplied) return;
			Data_JunkyardScale data = snapshot.Properties;
			if (data.NodeBaselineVersion < 1 || data.Nodes == null || data.Nodes.Count == 0 || !ScaleRules.IsValid(snapshot.Scale))
			{
				applied.NodeDefinitionsApplied = true;
				return;
			}
			bool changed = false;
			try
			{
				PartData source = part.PartData;
				if (source?.attachNodes != null)
				{
					PartData owned = (PartData)PartDataMemberwiseCloneMethod.Invoke(source, null)!;
					owned.attachNodes = new List<AttachNodeDefinition>(source.attachNodes);
					for (int i = 0; i < owned.attachNodes.Count; i++)
					{
						AttachNodeDefinition node = owned.attachNodes[i];
						Data_JunkyardScale.NodeBaseline baseline = data.Nodes.Find(candidate => string.Equals(candidate.Tag, node.nodeID, StringComparison.Ordinal));
						if (baseline == null) continue;
						Vector3 position = baseline.Position * snapshot.Scale;
						node.position = new Vector3d(position.x, position.y, position.z);
						owned.attachNodes[i] = node;
						changed = true;
					}
					if (changed) PartComponentPartDataProperty?.SetValue(part, owned);
				}
				if (PartAttachNodesByIdField?.GetValue(part) is Dictionary<string, AttachNodeData> attachNodes)
				{
					foreach (Data_JunkyardScale.NodeBaseline baseline in data.Nodes)
					{
						if (string.IsNullOrEmpty(baseline.Tag) || !attachNodes.TryGetValue(baseline.Tag, out AttachNodeData node) || node == null) continue;
						Vector3 position = baseline.Position * snapshot.Scale;
						node.Position = new Vector3d(position.x, position.y, position.z);
						changed = true;
					}
				}
				applied.NodeDefinitionsApplied = changed;
				if (changed)
				{
					ScalingLog.Debug("[Junkyard Scaling] Prepared flight attachment nodes part=" + part.PartName + " scale=" + snapshot.Scale + " nodes=" + data.Nodes.Count);
				}
			}
			catch (Exception exception)
			{
				UnityEngine.Debug.LogWarning("[Junkyard Scaling] Could not prepare flight attachment nodes for " + part.PartName + ": " + exception.GetBaseException().Message);
			}
		}

		internal static void RefreshFlightVFXManager(Component manager)
		{
			if (manager == null || ThrottleVFXManagerType == null || !ThrottleVFXManagerType.IsInstanceOfType(manager)) return;
			try
			{
				PartBehavior view = ThrottleVFXPartField?.GetValue(manager) as PartBehavior;
				Module_Engine engine = ThrottleVFXEngineModuleField?.GetValue(manager) as Module_Engine;
				PartComponent part = view?.Model;
				if (view == null || engine == null || part == null || !TryGetSnapshot(part, out Snapshot snapshot)) return;
				Data_Engine engineData = engine.DataEngine;
				if (part.TryGetModule<PartComponentModule_Engine>(out PartComponentModule_Engine componentEngine) && componentEngine != null && componentEngine.DataModules.TryGetByType<Data_Engine>(out Data_Engine componentData) && componentData != null)
				{
					engineData = componentData;
					engine.DataEngine = componentData;
					if (engine.DataModules != null) engine.DataModules[typeof(Data_Engine)] = componentData;
				}
				if (engineData == null) return;
				ThrottleVFXEngineDataField?.SetValue(manager, engineData);
				ApplyFlightVFXScale(view, manager, snapshot.Scale, part.PartName);
			}
			catch (Exception exception)
			{
				UnityEngine.Debug.LogWarning("[Junkyard Scaling] Could not refresh engine plume data: " + exception.GetBaseException().Message);
			}
		}

		internal static void ScaleConfiguredVolumetricPlume(Component source)
		{
			if (source == null || VolumetricPlumeSourceType == null || !VolumetricPlumeSourceType.IsInstanceOfType(source)) return;
			try
			{
				PartBehavior view = VolumetricPlumeOwnerPartField?.GetValue(source) as PartBehavior;
				PartComponent part = view?.Model;
				if (part == null || !TryGetSnapshot(part, out Snapshot snapshot)) return;
				ScaleVolumetricPlumeSource(source, snapshot.Scale, part.PartName);
			}
			catch (Exception exception)
			{
				UnityEngine.Debug.LogWarning("[Junkyard Scaling] Could not resolve scaled volumetric plume owner: " + exception.GetBaseException().Message);
			}
		}

		private static void ScaleVolumetricPlumeSource(Component source, float scale, string partName)
		{
			if (source == null || VolumetricPlumeSourceType == null || !VolumetricPlumeSourceType.IsInstanceOfType(source) || !ScaleRules.IsValid(scale)) return;
			if (VolumetricPlumeProfileField == null || VolumetricProfileCloneMethod == null || VolumetricProfileNozzleRadiusField == null || VolumetricProfileLengthScaleField == null)
			{
				UnityEngine.Debug.LogWarning("[Junkyard Scaling] Redux volumetric plume profile API is incomplete; leaving plume profile unchanged.");
				return;
			}
			try
			{
				object? currentProfile = VolumetricPlumeProfileField.GetValue(source);
				if (currentProfile == null) return;
				if (!FlightVolumetricPlumeScales.TryGetValue(source, out FlightVolumetricPlumeScale plumeScale))
				{
					plumeScale = new FlightVolumetricPlumeScale();
					FlightVolumetricPlumeScales.Add(source, plumeScale);
				}
				string engineType = VolumetricPlumeEngineTypeField?.GetValue(source)?.ToString() ?? "unknown";
				string sourcePartName = VolumetricPlumePartNameField?.GetValue(source) as string;
				if (string.IsNullOrEmpty(sourcePartName)) sourcePartName = partName;
				string profileKey = sourcePartName + "|" + engineType;
				if (!plumeScale.BaselineProfiles.TryGetValue(profileKey, out object baselineProfile))
				{
					baselineProfile = VolumetricProfileCloneMethod.Invoke(currentProfile, null)!;
					if (baselineProfile == null) return;
					plumeScale.BaselineProfiles.Add(profileKey, baselineProfile);
				}
				object scaledProfile = VolumetricProfileCloneMethod.Invoke(baselineProfile, null)!;
				if (scaledProfile == null) return;
				float baselineNozzleRadius = (float)VolumetricProfileNozzleRadiusField.GetValue(baselineProfile)!;
				float baselineLengthScale = (float)VolumetricProfileLengthScaleField.GetValue(baselineProfile)!;
				float scaledNozzleRadius = baselineNozzleRadius > 0f && !float.IsNaN(baselineNozzleRadius) && !float.IsInfinity(baselineNozzleRadius)
					? baselineNozzleRadius * scale
					: baselineNozzleRadius;
				float scaledLengthScale = baselineLengthScale * scale;
				VolumetricProfileNozzleRadiusField.SetValue(scaledProfile, scaledNozzleRadius);
				VolumetricProfileLengthScaleField.SetValue(scaledProfile, scaledLengthScale);
				VolumetricPlumeProfileField.SetValue(source, scaledProfile);
				if (plumeScale.LoggedProfileKeys.Add(profileKey))
				{
					float measuredRadius = VolumetricMeasuredNozzleRadiusProperty?.GetValue(source) is float radius ? radius : 0f;
					ScalingLog.Debug("[Junkyard Scaling] Scaled volumetric plume part=" + partName + " engineType=" + engineType + " scale=" + scale + " nozzleRadius=" + baselineNozzleRadius + "->" + scaledNozzleRadius + " measuredNozzleRadius=" + measuredRadius + " lengthScale=" + baselineLengthScale + "->" + scaledLengthScale);
				}
			}
			catch (Exception exception)
			{
				if (!FlightVolumetricPlumeScales.TryGetValue(source, out FlightVolumetricPlumeScale plumeScale) || !plumeScale.WarningLogged)
				{
					if (plumeScale == null)
					{
						plumeScale = new FlightVolumetricPlumeScale();
						FlightVolumetricPlumeScales.Add(source, plumeScale);
					}
					plumeScale.WarningLogged = true;
					UnityEngine.Debug.LogWarning("[Junkyard Scaling] Could not scale Redux volumetric plume: " + exception.GetBaseException().Message);
				}
			}
		}

		private static void ApplyFlightVFXScale(PartBehavior view, Component manager, float scale, string partName)
		{
			Transform visualRoot = manager.transform;
			FlightVisualScale visualScale = visualRoot.GetComponent<FlightVisualScale>();
			if (visualScale == null) visualScale = visualRoot.gameObject.AddComponent<FlightVisualScale>();
			visualScale.Apply(scale);
			int particleSystemsUpdated = 0;
			int plumeEmittersFound = 0;
			int volumetricPlumesFound = 0;
			Component[] effects = manager.GetComponentsInChildren<Component>(includeInactive: true);
			foreach (Component effect in effects)
			{
				if (effect == null) continue;
				if (VolumetricPlumeSourceType != null && VolumetricPlumeSourceType.IsInstanceOfType(effect))
				{
					ScaleVolumetricPlumeSource(effect, scale, partName);
					volumetricPlumesFound++;
				}
				if (ThrottleParticleSystemDataType != null && ThrottleParticleSystemDataType.IsInstanceOfType(effect))
				{
					if (!FlightThrottleParticleScales.TryGetValue(effect, out FlightThrottleParticleScale plumeScale))
					{
						plumeScale = new FlightThrottleParticleScale();
						FlightThrottleParticleScales.Add(effect, plumeScale);
					}
					plumeScale.Scale = scale;
					plumeScale.PartName = partName;
					plumeEmittersFound++;
				}
				if (effect.GetType().FullName != "UnityEngine.ParticleSystem") continue;
				try
				{
					PropertyInfo mainProperty = effect.GetType().GetProperty("main", BindingFlags.Instance | BindingFlags.Public);
					object main = mainProperty?.GetValue(effect);
					PropertyInfo scalingModeProperty = main?.GetType().GetProperty("scalingMode", BindingFlags.Instance | BindingFlags.Public);
					if (scalingModeProperty != null && scalingModeProperty.CanWrite)
					{
						scalingModeProperty.SetValue(main, Enum.Parse(scalingModeProperty.PropertyType, "Hierarchy"));
						particleSystemsUpdated++;
					}
				}
				catch
				{
				}
			}
			ScalingLog.Debug("[Junkyard Scaling] Scaled flight plume root part=" + partName + " scale=" + scale + " particles=" + particleSystemsUpdated + " dataEmitters=" + plumeEmittersFound + " volumetricSources=" + volumetricPlumesFound + " modelChild=" + visualRoot.IsChildOf(view.ModelTransform));
		}

		internal static void ScaleFlightThrottleParticleUpdate(Component effect)
		{
			if (effect == null || !FlightThrottleParticleScales.TryGetValue(effect, out FlightThrottleParticleScale plumeScale) || !ScaleRules.IsValid(plumeScale.Scale)) return;
			try
			{
				ParticleSystem particleSystem = effect.GetComponent<ParticleSystem>();
				if (particleSystem == null) return;
				ParticleSystem.MainModule main = particleSystem.main;
				ParticleSystemSimulationSpace simulationSpace = main.simulationSpace;

				// Redux's plume emitters can simulate in local, custom, or world space.
				// Apply dimensions to the particle curves after Redux refreshes them, so
				// every mode gets a matching plume width and length at the part's scale.
				main.scalingMode = ParticleSystemScalingMode.Local;
				bool controlSize = ThrottleParticleControlSizeField?.GetValue(effect) is bool sizeEnabled && sizeEnabled;
				bool controlSpeed = ThrottleParticleControlSpeedField?.GetValue(effect) is bool speedEnabled && speedEnabled;
				ParticleSystem.MinMaxCurve startSize;
				if (controlSize)
				{
					startSize = main.startSize;
				}
				else
				{
					if (!plumeScale.HasStartSizeBaseline)
					{
						plumeScale.StartSizeBaseline = main.startSize;
						plumeScale.HasStartSizeBaseline = true;
					}
					startSize = plumeScale.StartSizeBaseline;
				}
				main.startSize = ScaleParticleCurve(startSize, plumeScale.Scale);

				ParticleSystem.MinMaxCurve startSpeed;
				if (controlSpeed)
				{
					startSpeed = main.startSpeed;
				}
				else
				{
					if (!plumeScale.HasStartSpeedBaseline)
					{
						plumeScale.StartSpeedBaseline = main.startSpeed;
						plumeScale.HasStartSpeedBaseline = true;
					}
					startSpeed = plumeScale.StartSpeedBaseline;
				}
				main.startSpeed = ScaleParticleCurve(startSpeed, plumeScale.Scale);
				if (!plumeScale.Logged)
				{
					plumeScale.Logged = true;
					ScalingLog.Debug("[Junkyard Scaling] Applied plume size/speed part=" + plumeScale.PartName + " scale=" + plumeScale.Scale + " simulationSpace=" + simulationSpace + " startSize=" + main.startSizeMultiplier + " startSpeed=" + main.startSpeedMultiplier);
				}
			}
			catch (Exception exception)
			{
				UnityEngine.Debug.LogWarning("[Junkyard Scaling] Could not scale plume values: " + exception.GetBaseException().Message);
			}
		}

		private static ParticleSystem.MinMaxCurve ScaleParticleCurve(ParticleSystem.MinMaxCurve curve, float scale)
		{
			switch (curve.mode)
			{
				case ParticleSystemCurveMode.Constant:
					curve.constant *= scale;
					break;
				case ParticleSystemCurveMode.TwoConstants:
					curve.constantMin *= scale;
					curve.constantMax *= scale;
					break;
				default:
					curve.curveMultiplier *= scale;
					break;
			}
			return curve;
		}

		internal static bool TryRestore(PartComponent part, out float scale)
		{
			scale = 1f;
			Guid partId = part.GlobalId.Guid;
			Data_JunkyardScale? liveData = null;
			if (part.TryGetModule(typeof(PartComponentModule_JunkyardScale), out var scaleModule) &&
				scaleModule?.DataModules != null &&
				scaleModule.DataModules.TryGetValue(typeof(Data_JunkyardScale), out var liveDataValue) &&
				liveDataValue is Data_JunkyardScale typedLiveData)
			{
				liveData = typedLiveData;
			}
			bool hasLivePartState = liveData != null;
			if (liveData != null && Math.Abs(liveData.Scale - 1f) <= 0.001f)
			{
				// A live 1x module is authoritative. Skip the expensive resource, mass,
				// engine and module-field restore path for ordinary unscaled parts.
				// Also clear any stale per-GUID state left by an earlier vessel.
				Applied unscaledApplied = GetAppliedState(part);
				if (!unscaledApplied.UnitScaleConfirmed)
				{
					Launches.Remove(partId);
					ScalingCameraZoom.RemovePartScale(partId);
					FlightScalePersistence.Remember(partId, liveData, part.PartName);
					FlightScalePersistence.Flush();
					unscaledApplied.UnitScaleConfirmed = true;
				}
				unscaledApplied.StructuralApplied = true;
				unscaledApplied.EngineApplied = true;
				unscaledApplied.SolarPanelApplied = true;
				unscaledApplied.MassApplied = true;
				unscaledApplied.ResourcesApplied = true;
				scale = 1f;
				return true;
			}
			bool loadedPersistentState = !hasLivePartState && !Launches.ContainsKey(partId);
			if (!TryGetSnapshot(part, out Snapshot value)) return false;
			// The part-component module travels with this particular craft save and is the
			// authoritative source. GUIDs may be reused during VAB launches/reloads.
			Launches[partId] = value;
			if (RecoverResourceBaselines(part, value.Properties))
			{
				value = new Snapshot(value.Properties, value.PartName);
				Launches[partId] = value;
				FlightScalePersistence.Remember(partId, value.Properties, part.PartName);
				FlightScalePersistence.Flush();
				ScalingLog.Debug("[Junkyard Scaling] Recovered and persisted missing resource baselines from part definition part=" + part.PartName + " resources=" + value.Resources.Count);
			}
			if (loadedPersistentState) ScalingLog.Debug("[Junkyard Scaling] Loaded persistent flight state part=" + part.PartName + " scale=" + value.Scale + " nodes=" + (value.Properties.Nodes?.Count ?? 0) + " resources=" + value.Resources.Count + " crashBaseline=" + value.Properties.CrashToleranceBaseline);
			scale = value.Scale;
			Applied applied = GetAppliedState(part);
			ApplyFlightAttachmentNodes(part, value, applied);
			if (!applied.StructuralApplied)
			{
				Module_JunkyardScale.ApplyFlightStructuralProperties(part, value.Properties, value.ScalePartProperties);
				applied.StructuralApplied = true;
			}
			if (!applied.EngineApplied)
			{
				applied.EngineApplied = Module_JunkyardScale.ApplyFlightEngineProperties(part, value.Properties, value.ScalePartProperties);
				if (applied.EngineApplied && applied.StructuralApplied)
				{
					ScalingLog.Debug("[Junkyard Scaling] Flight launch properties synced part=" + part.PartName + " scale=" + scale + " engine=" + (value.Properties.EngineThrustBaselineVersion > 0));
				}
			}
			if (!applied.SolarPanelApplied)
			{
				applied.SolarPanelApplied = Module_JunkyardScale.ApplyFlightSolarPanelProperties(part, value.Properties, value.ScalePartProperties);
			}
			if (!applied.MassApplied)
			{
				applied.MassApplied = TryApplyFlightMass(part, value.Properties, value.ScalePartProperties);
			}
			if (applied.ResourcesApplied) return true;
			ResourceContainer partResourceContainer = part.PartResourceContainer;
			ResourceDefinitionDatabase resourceDefinitionDatabase = GameManager.Instance?.Game?.ResourceDefinitionDatabase;
			if (partResourceContainer == null || resourceDefinitionDatabase == null)
			{
				return true;
			}
			double volume = value.ScalePartProperties ? new ScaleRules(scale).Volume : 1.0;
			bool flag = true;
			foreach (var resource in value.Resources)
			{
				ResourceDefinitionID resourceIDFromName = resourceDefinitionDatabase.GetResourceIDFromName(resource.Name);
				if (!resourceDefinitionDatabase.IsValidResourceID(resourceIDFromName))
				{
					if (applied.ResourceCapacityFailures.Add(resource.Name))
					{
						UnityEngine.Debug.LogWarning("[Junkyard Scaling] Resource definition unavailable during flight restore part=" + part.PartName + " resource=" + resource.Name);
					}
					flag = false;
					continue;
				}
				double resourceCapacityUnits = partResourceContainer.GetResourceCapacityUnits(resourceIDFromName);
				double num = resource.Capacity * volume;
				if (!(Math.Abs(resourceCapacityUnits - num) < 0.0001))
				{
					double resourceStoredUnits = partResourceContainer.GetResourceStoredUnits(resourceIDFromName);
					double num2 = ((resourceCapacityUnits > 0.0) ? Math.Max(0.0, Math.Min(1.0, resourceStoredUnits / resourceCapacityUnits)) : 1.0);
					partResourceContainer.SetResourceCapacity(resourceIDFromName, num);
					if (applied.ResourceStoredUnitsRestored.Add(resource.Name))
					{
						partResourceContainer.SetResourceStoredUnits(resourceIDFromName, num * num2);
					}
					double resultingCapacity = partResourceContainer.GetResourceCapacityUnits(resourceIDFromName);
					if (Math.Abs(resultingCapacity - num) > 0.0001)
					{
						if (applied.ResourceCapacityFailures.Add(resource.Name))
						{
							UnityEngine.Debug.LogWarning("[Junkyard Scaling] Resource capacity did not stick part=" + part.PartName + " resource=" + resource.Name + " before=" + resourceCapacityUnits + " target=" + num + " after=" + resultingCapacity);
						}
						flag = false;
					}
				}
			}
			if (!flag)
			{
				return true;
			}
			applied.ResourcesApplied = true;
			ScalingLog.Debug("[Junkyard Scaling] Restored local launch snapshot scale=" + scale + " resources=" + value.Resources.Count + " part=" + part.PartName);
			return true;
		}

		private static bool TryApplyFlightMass(PartComponent part, Data_JunkyardScale savedData, bool enabled)
		{
			if (part == null || savedData == null || !ScaleRules.IsValid(savedData.Scale) ||
				double.IsNaN(savedData.OriginalDryMass) || double.IsInfinity(savedData.OriginalDryMass) || savedData.OriginalDryMass < 0.0)
			{
				return false;
			}

			if (!part.TryGetModule(typeof(PartComponentModule_JunkyardScale), out var foundModule) || foundModule == null)
			{
				try
				{
					Data_JunkyardScale moduleData = FlightScalePersistence.FlightScaleRecord.From(savedData).ToData();
					PartComponentModule_JunkyardScale newModule = new PartComponentModule_JunkyardScale
					{
						DataModules = new ModuleDataList()
					};
					newModule.DataModules.Add(typeof(Data_JunkyardScale), moduleData);
					Dictionary<Type, JObject> pendingState = new Dictionary<Type, JObject>
					{
						[typeof(Data_JunkyardScale)] = JObject.FromObject(FlightScalePersistence.FlightScaleRecord.From(savedData))
					};
					part.AddModule(typeof(PartComponentModule_JunkyardScale), newModule, pendingState);
					if (!part.TryGetModule(typeof(PartComponentModule_JunkyardScale), out foundModule) || foundModule == null) return false;
					ScalingLog.Debug("[Junkyard Scaling] Registered missing flight scale module for mass restore part=" + part.PartName);
				}
				catch (Exception exception)
				{
					UnityEngine.Debug.LogWarning("[Junkyard Scaling] Could not register flight scale module for " + part.PartName + ": " + exception.GetBaseException().Message);
					return false;
				}
			}
			if (foundModule.DataModules == null ||
				!foundModule.DataModules.TryGetValue(typeof(Data_JunkyardScale), out var dataValue) ||
				dataValue is not Data_JunkyardScale liveData) return false;

			try
			{
				EntityManager manager = liveData.GetBoundManager();
				Entity entity = liveData.Entity;
				if (!manager.Exists(entity)) return false;
				double volume = enabled ? new ScaleRules(savedData.Scale).Volume : 1.0;
				double massDelta = enabled ? savedData.OriginalDryMass * (volume - 1.0) : 0.0;
				if (double.IsNaN(massDelta) || double.IsInfinity(massDelta) || massDelta > float.MaxValue || massDelta < float.MinValue) return false;
				MassModifierData modifier = new MassModifierData { Value = (float)massDelta };
				if (manager.HasComponent<MassModifierData>(entity)) manager.SetComponentData(entity, modifier);
				else manager.AddComponentData(entity, modifier);
				ScalingLog.Debug("[Junkyard Scaling] Applied flight mass modifier value=" + modifier.Value + " part=" + part.PartName + " scale=" + savedData.Scale + " path=module-entity");
				return true;
			}
			catch (Exception exception)
			{
				UnityEngine.Debug.LogWarning("[Junkyard Scaling] Flight mass modifier deferred for " + part.PartName + ": " + exception.GetBaseException().Message);
				return false;
			}
		}

		internal static bool TryApplyViewEngine(PartBehavior view, PartComponent part)
		{
			if (view == null || part == null || !TryGetSnapshot(part, out Snapshot value)) return false;
			Module_Engine? engineModule = view.GetModule<Module_Engine>();
			if (engineModule == null) engineModule = view.GetComponent<Module_Engine>();
			if (engineModule == null)
			{
				if (value.Properties.EngineThrustBaselineVersion < 1) return true;
				UnityEngine.Debug.LogWarning("[Junkyard Scaling] Flight view engine is not ready on " + part.PartName);
				return false;
			}
			if (ViewEngineRestored.TryGetValue(engineModule, out Applied alreadyApplied) && alreadyApplied.ViewEngineScale == value.Scale) return true;
			bool applied = Module_JunkyardScale.ApplyFlightViewEngineProperties(engineModule, part, value.Properties, value.ScalePartProperties);
			ApplyFlightVFXManagers(view, engineModule, value.Scale, part.PartName);
			if (applied)
			{
				if (!ViewEngineRestored.TryGetValue(engineModule, out alreadyApplied))
				{
					alreadyApplied = new Applied();
					ViewEngineRestored.Add(engineModule, alreadyApplied);
				}
				alreadyApplied.ViewEngineScale = value.Scale;
			}
			return applied;
		}

		internal static void TryApplyViewModuleProperties(PartBehavior view, PartComponent part)
		{
			if (view == null || part == null || !TryGetSnapshot(part, out Snapshot snapshot)) return;
			Data_JunkyardScale scaleData = snapshot.Properties;
			bool enabled = snapshot.ScalePartProperties;
			Module_RCS? rcs = view.GetModule<Module_RCS>() ?? view.GetComponent<Module_RCS>();
			ModuleData? rcsData = rcs != null ? RcsDataField?.GetValue(rcs) as ModuleData : null;
			if (rcs != null && rcsData != null)
			{
				ViewRcsState state = ViewRcsStates.GetOrCreateValue(rcs);
				ModuleFieldScaling.CaptureRuntimeDataObject(rcsData, scaleData, part.GlobalId.Guid, part.PartName);
				double baselineThrust = GetModuleFieldBaseline(scaleData, "KSP.Modules.Data_RCS", "maxThrust");
				if (!state.HasBaseMaxFuelFlow && RcsMaxFuelFlowField != null && baselineThrust > 0.0)
				{
					double currentFlow = Convert.ToDouble(RcsMaxFuelFlowField.GetValue(rcs));
					double currentThrust = GetRuntimeModuleFieldValue(rcsData, "maxThrust");
					if (currentFlow > 0.0 && !double.IsNaN(currentFlow) && !double.IsInfinity(currentFlow))
					{
						state.BaseMaxFuelFlow = currentThrust > 0.0 ? currentFlow * baselineThrust / currentThrust : currentFlow;
						state.HasBaseMaxFuelFlow = true;
					}
				}
				ModuleFieldScaling.ApplyToRuntimeDataObject(rcsData, scaleData, snapshot.Scale, enabled, part.GlobalId.Guid, part.PartName);
				if (state.HasBaseMaxFuelFlow && RcsMaxFuelFlowField != null && baselineThrust > 0.0)
				{
					double desiredThrust = enabled
						? baselineThrust * Math.Pow(snapshot.Scale, 2.0) * ScaleRules.RcsThrustMultiplier
						: baselineThrust;
					RcsMaxFuelFlowField.SetValue(rcs, state.BaseMaxFuelFlow * desiredThrust / baselineThrust);
				}
			}

			Module_Parachute? parachute = view.GetModule<Module_Parachute>() ?? view.GetComponent<Module_Parachute>();
			ModuleData? parachuteData = parachute != null ? ParachuteDataField?.GetValue(parachute) as ModuleData : null;
			if (parachuteData != null)
				ModuleFieldScaling.ApplyToRuntimeDataObject(parachuteData, scaleData, snapshot.Scale, enabled, part.GlobalId.Guid, part.PartName);
			Data_Drag? parachuteDragData = parachute != null ? ParachuteDragField?.GetValue(parachute) as Data_Drag : null;
			if (parachuteDragData != null)
				ApplyParachuteDragScale(parachuteDragData, snapshot.Scale, enabled);

			Module_ReactionWheel? reactionWheel = view.GetModule<Module_ReactionWheel>() ?? view.GetComponent<Module_ReactionWheel>();
			ModuleData? reactionWheelData = reactionWheel != null ? ReactionWheelDataField?.GetValue(reactionWheel) as ModuleData : null;
			if (reactionWheelData != null)
				ModuleFieldScaling.ApplyToRuntimeDataObject(reactionWheelData, scaleData, snapshot.Scale, enabled, part.GlobalId.Guid, part.PartName);

			Module_DockingNode? dockingNode = view.GetModule<Module_DockingNode>() ?? view.GetComponent<Module_DockingNode>();
			ModuleData? dockingNodeData = dockingNode != null ? DockingNodeDataField?.GetValue(dockingNode) as ModuleData : null;
			if (dockingNodeData != null)
				ModuleFieldScaling.ApplyToRuntimeDataObject(dockingNodeData, scaleData, snapshot.Scale, enabled, part.GlobalId.Guid, part.PartName);

			Module_WheelSuspension? wheelSuspension = view.GetModule<Module_WheelSuspension>() ?? view.GetComponent<Module_WheelSuspension>();
			ModuleData? wheelSuspensionData = wheelSuspension != null ? WheelSuspensionDataField?.GetValue(wheelSuspension) as ModuleData : null;
			if (wheelSuspensionData != null)
				ModuleFieldScaling.ApplyToRuntimeDataObject(wheelSuspensionData, scaleData, snapshot.Scale, enabled, part.GlobalId.Guid, part.PartName);

			Module_ResourceIntake? intake = view.GetModule<Module_ResourceIntake>() ?? view.GetComponent<Module_ResourceIntake>();
			ModuleData? intakeData = intake != null ? ResourceIntakeDataField?.GetValue(intake) as ModuleData : null;
			if (intakeData != null)
				ModuleFieldScaling.ApplyToRuntimeDataObject(intakeData, scaleData, snapshot.Scale, enabled, part.GlobalId.Guid, part.PartName);
		}

		private static double GetRuntimeModuleFieldValue(ModuleData data, string fieldName)
		{
			try
			{
				FieldInfo? field = data.GetType().GetField(fieldName, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
				return field != null ? Convert.ToDouble(field.GetValue(data)) : 0.0;
			}
			catch { return 0.0; }
		}

		private static bool ApplyParachuteDragScale(Data_Drag data, float partScale, bool enabled)
		{
			try
			{
				if (data?.cubes == null || DragCubeAreaField == null || DragCubeDepthField == null || !ScaleRules.IsValid(partScale)) return false;
				float targetScale = enabled ? partScale : 1f;
				if (Math.Abs(targetScale - 1f) < 0.0001f && !ParachuteDragScales.TryGetValue(data, out _)) return true;
				ParachuteDragScaleState state = ParachuteDragScales.GetOrCreateValue(data);
				if (!state.HasBaseline)
				{
					foreach (DragCube cube in data.cubes)
					{
						float[]? area = cube.Area;
						float[]? depth = cube.Depth;
						if (area == null || depth == null) continue;
						state.Cubes.Add(new DragCubeScaleBaseline
						{
							Name = cube.Name,
							Area = (float[])area.Clone(),
							Depth = (float[])depth.Clone(),
							Center = cube.Center,
							Size = cube.Size
						});
					}
					state.HasBaseline = state.Cubes.Count > 0;
				}
				if (!state.HasBaseline || Math.Abs(state.AppliedScale - targetScale) < 0.0001f) return state.HasBaseline;
				float areaScale = targetScale * targetScale;
				foreach (DragCubeScaleBaseline baseline in state.Cubes)
				{
					DragCube? cube = data.cubes.FirstOrDefault(value => string.Equals(value.Name, baseline.Name, StringComparison.Ordinal));
					if (cube == null) continue;
					float[] scaledArea = new float[baseline.Area.Length];
					float[] scaledDepth = new float[baseline.Depth.Length];
					for (int i = 0; i < scaledArea.Length; i++) scaledArea[i] = baseline.Area[i] * areaScale;
					for (int i = 0; i < scaledDepth.Length; i++) scaledDepth[i] = baseline.Depth[i] * targetScale;
					DragCubeAreaField.SetValue(cube, scaledArea);
					DragCubeDepthField.SetValue(cube, scaledDepth);
					cube.Center = baseline.Center * targetScale;
					cube.Size = baseline.Size * targetScale;
				}
				data.SetDragWeightsList();
				data.UpdateExposedArea = true;
				data.MarkCubesChanged();
				state.AppliedScale = targetScale;
				return true;
			}
			catch { return false; }
		}

		private static double GetModuleFieldBaseline(Data_JunkyardScale scaleData, string dataType, string fieldName)
		{
			if (scaleData.ModuleFieldBaselines == null) return 0.0;
			Data_JunkyardScale.ModuleFieldBaseline? baseline = scaleData.ModuleFieldBaselines.Find(b =>
				string.Equals(b.DataType, dataType, StringComparison.Ordinal) &&
				string.Equals(b.FieldName, fieldName, StringComparison.Ordinal));
			return baseline?.Value ?? 0.0;
		}

		internal static void ScaleFlightJointBreakLimits(PartBehavior firstView, PartBehavior secondView, ref float breakForce, ref float breakTorque)
		{
			try
			{
				PartComponent first = firstView?.Model;
				PartComponent second = secondView?.Model;
				if (first == null || second == null) return;
				GetJointStructuralValues(first, out double firstBaselineForce, out double firstBaselineTorque, out double firstScale, out bool firstIsWheel);
				GetJointStructuralValues(second, out double secondBaselineForce, out double secondBaselineTorque, out double secondScale, out bool secondIsWheel);
				double largestScale = Math.Max(firstScale, secondScale);
				if (largestScale <= 1.001 || !ScaleRules.IsValid(largestScale)) return;
				double currentForce = Math.Min(first.BreakingForce, second.BreakingForce);
				double currentTorque = Math.Min(first.BreakingTorque, second.BreakingTorque);
				double baselineForce = Math.Min(firstBaselineForce, secondBaselineForce);
				double baselineTorque = Math.Min(firstBaselineTorque, secondBaselineTorque);
				double forceExponent = firstIsWheel || secondIsWheel ? 3.0 : 2.0;
				double forceTolerance = firstIsWheel || secondIsWheel ? ScaleRules.WheelStressToleranceMultiplier : ScaleRules.JointStressToleranceMultiplier;
				double forceMultiplier = GetJointStrengthMultiplier(baselineForce, currentForce, largestScale, forceExponent, forceTolerance);
				double torqueTolerance = firstIsWheel || secondIsWheel ? ScaleRules.WheelStressToleranceMultiplier : ScaleRules.JointStressToleranceMultiplier;
				double torqueMultiplier = GetJointStrengthMultiplier(baselineTorque, currentTorque, largestScale, 3.0, torqueTolerance);
				float originalForce = breakForce;
				float originalTorque = breakTorque;
				breakForce = ScaleJointLimit(breakForce, forceMultiplier);
				breakTorque = ScaleJointLimit(breakTorque, torqueMultiplier);
				ScalingLog.Debug("[Junkyard Scaling] Joint limit calculation " + first.PartName + " -> " + second.PartName + " scales=" + firstScale + "/" + secondScale + " multipliers=" + forceMultiplier + "/" + torqueMultiplier + " breakForce=" + originalForce + "->" + breakForce + " breakTorque=" + originalTorque + "->" + breakTorque);
			}
			catch (Exception exception)
			{
				UnityEngine.Debug.LogWarning("[Junkyard Scaling] Could not scale Redux joint break limits: " + exception.GetBaseException().Message);
			}
		}

		private static void GetJointStructuralValues(PartComponent part, out double baselineForce, out double baselineTorque, out double scale, out bool isWheel)
		{
			JointStructuralInfo info = JointStructuralInfoCache.GetValue(part, static key => CreateJointStructuralInfo(key));
			baselineForce = info.BaselineForce;
			baselineTorque = info.BaselineTorque;
			scale = info.Scale;
			isWheel = info.IsWheel;
		}

		private static JointStructuralInfo CreateJointStructuralInfo(PartComponent part)
		{
			JointStructuralInfo info = new JointStructuralInfo
			{
				BaselineForce = part.BreakingForce,
				BaselineTorque = part.BreakingTorque
			};

			if (part.TryGetModule(typeof(PartComponentModule_JunkyardScale), out var foundModule) &&
				foundModule?.DataModules != null &&
				foundModule.DataModules.TryGetValue(typeof(Data_JunkyardScale), out var dataValue) &&
				dataValue is Data_JunkyardScale liveData && ScaleRules.IsValid(liveData.Scale))
			{
				if (liveData.GetScalePartProperties()) info.Scale = liveData.Scale;
				info.IsWheel = ModuleFieldScaling.HasWheelModule(liveData) ||
					ModuleFieldScaling.HasWheelModule(part.PartData?.serializedPartModules);
				if (liveData.StructuralBaselineVersion >= 1)
				{
					info.BaselineForce = liveData.BreakingForceBaseline;
					info.BaselineTorque = liveData.BreakingTorqueBaseline;
				}
				return info;
			}

			// Older saves may only have the transient/persistent snapshot. Resolve it once;
			// the joint callback can run repeatedly during flight physics.
			if (TryGetSnapshot(part, out Snapshot snapshot))
			{
				if (snapshot.ScalePartProperties && ScaleRules.IsValid(snapshot.Scale)) info.Scale = snapshot.Scale;
				info.IsWheel = ModuleFieldScaling.HasWheelModule(snapshot.Properties) ||
					ModuleFieldScaling.HasWheelModule(part.PartData?.serializedPartModules);
				if (snapshot.Properties.StructuralBaselineVersion >= 1)
				{
					info.BaselineForce = snapshot.Properties.BreakingForceBaseline;
					info.BaselineTorque = snapshot.Properties.BreakingTorqueBaseline;
				}
			}
			return info;
		}

		private static double GetJointStrengthMultiplier(double baselineLimit, double currentLimit, double scale, double exponent, double toleranceMultiplier)
		{
			if (!(baselineLimit > 0.0) || !(currentLimit > 0.0) || double.IsNaN(baselineLimit) || double.IsInfinity(baselineLimit) || double.IsNaN(currentLimit) || double.IsInfinity(currentLimit)) return 1.0;
			double desiredLimit = baselineLimit * toleranceMultiplier * Math.Pow(scale, exponent);
			double multiplier = desiredLimit / currentLimit;
			return double.IsNaN(multiplier) || double.IsInfinity(multiplier) || multiplier <= 1.001 ? 1.0 : Math.Min(multiplier, float.MaxValue);
		}

		private static float ScaleJointLimit(float currentLimit, double multiplier)
		{
			if (!(currentLimit > 0f) || float.IsNaN(currentLimit) || float.IsInfinity(currentLimit) || multiplier <= 1.001) return currentLimit;
			return (float)Math.Min((double)currentLimit * multiplier, float.MaxValue);
		}

		private static void ApplyFlightVFXManagers(PartBehavior view, Module_Engine engine, float scale, string partName)
		{
			if (ThrottleVFXManagerType == null) return;
			Component[] components = view.GetComponentsInChildren<Component>(includeInactive: true);
			foreach (Component component in components)
			{
				if (component != null && ThrottleVFXManagerType.IsInstanceOfType(component))
				{
					ThrottleVFXEngineModuleField?.SetValue(component, engine);
					ThrottleVFXEngineDataField?.SetValue(component, engine.DataEngine);
					ApplyFlightVFXScale(view, component, scale, partName);
				}
			}
		}
	}
	[HarmonyPatch(typeof(PartOwnerBehavior), "GetBreakLimits")]
	internal static class FlightJointBreakLimitsPatch
	{
		private static void Postfix(PartBehavior __0, PartBehavior __1, ref float __5, ref float __6)
		{
			FlightScaleBridge.ScaleFlightJointBreakLimits(__0, __1, ref __5, ref __6);
		}
	}
	[HarmonyPatch]
	internal static class FlightThrottleParticleUpdatePatch
	{
		private static MethodBase? TargetMethod()
		{
			Type? type = typeof(Module_Engine).Assembly.GetType("KSP.VFX.ThrottleParticleSystemData");
			return type?.GetMethod("UpdateVisuals", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
		}

		private static void Postfix(Component __instance)
		{
			FlightScaleBridge.ScaleFlightThrottleParticleUpdate(__instance);
		}
	}
	[HarmonyPatch(typeof(PartComponent), "ApplyAttachNodeStates")]
	internal static class FlightAttachmentNodeScalePatch
	{
		private static void Prefix(PartComponent __instance)
		{
			FlightScaleBridge.PrepareFlightAttachmentNodes(__instance);
		}
	}
	[HarmonyPatch(typeof(PartComponent), "OnPartDestroyed", new Type[] { typeof(bool) })]
	internal static class DestroyedPartScaleCleanupPatch
	{
		private static void Postfix(PartComponent __instance)
		{
			Guid id = __instance?.GlobalId.Guid ?? Guid.Empty;
			ScalingCameraZoom.RemovePartScale(id);
			FlightScaleBridge.Forget(id);
		}
	}
	[HarmonyPatch(typeof(PartComponent), "OnDispose")]
	internal static class DisposedPartScaleCleanupPatch
	{
		private static void Postfix(PartComponent __instance)
		{
			Guid id = __instance?.GlobalId.Guid ?? Guid.Empty;
			ScalingCameraZoom.RemovePartScale(id);
			FlightScaleBridge.Forget(id);
		}
	}
	[HarmonyPatch]
	internal static class FlightThrottleVFXInitializationPatch
	{
		private static MethodBase? TargetMethod()
		{
			Type? type = typeof(Module_Engine).Assembly.GetType("KSP.VFX.ThrottleVFXManager");
			return type?.GetMethod("InitFXData", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
		}

		private static void Postfix(Component __instance)
		{
			FlightScaleBridge.RefreshFlightVFXManager(__instance);
		}
	}
	[HarmonyPatch]
	internal static class FlightVolumetricPlumeConfigurePatch
	{
		private static MethodBase? TargetMethod()
		{
			Type? type = typeof(Module_Engine).Assembly.GetType("Redux.VFX.Plume.Volumetric.VolumetricPlumeSource");
			return type?.GetMethod("Configure", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
		}

		private static void Postfix(Component __instance)
		{
			FlightScaleBridge.ScaleConfiguredVolumetricPlume(__instance);
		}
	}
	[HarmonyPatch(typeof(Module_ResourceIntake), "OnModuleFixedUpdate")]
	internal static class ResourceIntakeTransformRecoveryPatch
	{
		private sealed class RecoveryState
		{
			internal float NextResolveAt;
			internal bool LoggedStale;
			internal bool LoggedRecovered;
		}

		private static readonly ConditionalWeakTable<Module_ResourceIntake, RecoveryState> States = new ConditionalWeakTable<Module_ResourceIntake, RecoveryState>();
		private static readonly FieldInfo? IntakeTransformField = typeof(Module_ResourceIntake).GetField("intakeTransform", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
		private static readonly FieldInfo? IntakeDataField = typeof(Module_ResourceIntake).GetField("dataResourceIntake", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);

		private static void Prefix(Module_ResourceIntake __instance)
		{
			try
			{
				if (__instance == null || IntakeTransformField == null) return;
				PartBehavior? part = __instance.part;
				Transform? modelRoot = part?.ModelTransform;
				if (part == null || modelRoot == null) return;
				Transform? existing = IntakeTransformField.GetValue(__instance) as Transform;
				if (existing != null && (existing == modelRoot || existing.IsChildOf(modelRoot))) return;
				RecoveryState state = States.GetOrCreateValue(__instance);
				float now = Time.realtimeSinceStartup;
				if (now < state.NextResolveAt) return;
				state.NextResolveAt = now + 0.25f;
				if (existing != null && !state.LoggedStale)
				{
					state.LoggedStale = true;
					ScalingLog.Debug("[Junkyard Scaling] Intake transform belongs to an old model; rebinding after launch part=" + (part.Model?.PartName ?? "<unknown>"));
				}
				if (IntakeDataField?.GetValue(__instance) is not Data_ResourceIntake data || string.IsNullOrEmpty(data.intakeTransformName)) return;

				// Redux resolves the named intake transform once in InitProperties. A
				// VAB-to-flight transition can retain a valid Transform from the builder,
				// so a null check alone misses it. Rebind when it is not under the live
				// flight model, retrying after the hierarchy becomes available.
				Transform? intakeTransform = part.FindModelTransform(data.intakeTransformName);
				if (intakeTransform == null || (intakeTransform != modelRoot && !intakeTransform.IsChildOf(modelRoot))) return;
				IntakeTransformField.SetValue(__instance, intakeTransform);
				if (!state.LoggedRecovered)
				{
					state.LoggedRecovered = true;
					ScalingLog.Debug("[Junkyard Scaling] Rebound intake transform to live model part=" + (part.Model?.PartName ?? "<unknown>") + " transform=" + data.intakeTransformName);
				}
			}
			catch (Exception exception)
			{
				ScalingLog.Debug("[Junkyard Scaling] Intake transform recovery deferred: " + exception.GetBaseException().Message);
			}
		}
	}
	[HarmonyPatch(typeof(PartComponentModule_ResourceIntake), "OnUpdate")]
	internal static class ResourceIntakeRequestRecoveryPatch
	{
		private sealed class RecoveryState
		{
			internal bool Ready;
			internal bool LoggedMissing;
			internal bool LoggedRecovered;
			internal float RetryAfter;
		}

		private static readonly ConditionalWeakTable<PartComponentModule_ResourceIntake, RecoveryState> States = new ConditionalWeakTable<PartComponentModule_ResourceIntake, RecoveryState>();
		private static readonly FieldInfo? IntakeDataField = typeof(PartComponentModule_ResourceIntake).GetField("dataResourceIntake", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
		private static readonly PropertyInfo? RequestBrokerProperty = typeof(PartComponentModule).GetProperty("resourceFlowRequestBroker", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);

		private static bool Prefix(PartComponentModule_ResourceIntake __instance)
		{
			if (__instance == null) return false;
			RecoveryState state = States.GetOrCreateValue(__instance);
			if (state.Ready) return true;
			float now = Time.realtimeSinceStartup;
			if (now < state.RetryAfter) return false;
			state.RetryAfter = now + 1f;
			try
			{
				if (__instance.DataModules == null || !__instance.DataModules.TryGetByType<Data_ResourceIntake>(out Data_ResourceIntake data) || data == null)
				{
					if (!state.LoggedMissing)
					{
						state.LoggedMissing = true;
						ScalingLog.Debug("[Junkyard Scaling] Intake simulation data not bound at start; waiting for Redux module data.");
					}
					return false;
				}

				if (IntakeDataField != null && !ReferenceEquals(IntakeDataField.GetValue(__instance), data))
					IntakeDataField.SetValue(__instance, data);
				ResourceFlowRequestBroker? broker = RequestBrokerProperty?.GetValue(__instance) as ResourceFlowRequestBroker;
				if (broker == null) return false;
				bool resourceIdReady = data.IntakeResourceID != ResourceDefinitionID.InvalidID;
				if (!resourceIdReady && !string.IsNullOrEmpty(data.resourceName))
				{
					ResourceDefinitionDatabase? database = GameManager.Instance?.Game?.ResourceDefinitionDatabase;
					if (database != null)
					{
						ResourceDefinitionID resolvedId = database.GetResourceIDFromName(data.resourceName);
						if (database.IsValidResourceID(resolvedId))
						{
							data.IntakeResourceID = resolvedId;
							resourceIdReady = true;
						}
					}
				}
				bool requestReady = data.RequestEntity != Entity.Null && broker.HasRequest(data.RequestEntity);
				if (!resourceIdReady || !requestReady)
				{
					data.SetupResourceRequest(broker);
					resourceIdReady = data.IntakeResourceID != ResourceDefinitionID.InvalidID;
					requestReady = data.RequestEntity != Entity.Null && broker.HasRequest(data.RequestEntity);
				}
				if (!resourceIdReady || !requestReady)
				{
					if (!state.LoggedMissing)
					{
						state.LoggedMissing = true;
						UnityEngine.Debug.LogWarning("[Junkyard Scaling] Intake request is still unavailable part=" +
							(__instance.Part?.PartName ?? "<unknown>") + " resource=" + data.resourceName +
							" idReady=" + resourceIdReady + " requestReady=" + requestReady +
							" area=" + data.area + " intakeSpeed=" + data.intakeSpeed);
					}
					return false;
				}
				state.Ready = true;
				if (state.LoggedMissing && !state.LoggedRecovered)
				{
					state.LoggedRecovered = true;
					ScalingLog.Debug("[Junkyard Scaling] Intake resource request recovered after data initialization.");
				}
				return true;
			}
			catch (Exception exception)
			{
				if (!state.LoggedMissing)
				{
					state.LoggedMissing = true;
					ScalingLog.Debug("[Junkyard Scaling] Intake request setup is not ready yet: " + exception.GetBaseException().Message);
				}
				return false;
			}
		}
	}
	[HarmonyPatch(typeof(PartComponentModule_ResourceConverter), "OnStart", new Type[] { typeof(double) })]
	internal static class FlightResourceConverterScaleAfterStartPatch
	{
		private static readonly MethodInfo? ResourceConverterSetResourceRatesMethod = typeof(PartComponentModule_ResourceConverter).GetMethod("SetResourceRates", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);

		private static void Postfix(PartComponentModule_ResourceConverter __instance)
		{
			try
			{
				PartComponent? part = __instance?.Part;
				if (part == null) return;
				Data_JunkyardScale? scaleData = null;
				if (part.TryGetModule(typeof(PartComponentModule_JunkyardScale), out PartComponentModule? scaleModule) &&
					scaleModule?.DataModules != null &&
					scaleModule.DataModules.TryGetValue(typeof(Data_JunkyardScale), out ModuleData liveData) &&
					liveData is Data_JunkyardScale typedData)
				{
					scaleData = typedData;
				}
				else if (!FlightScalePersistence.TryGetState(part.GlobalId.Guid, part.PartName, out scaleData!))
				{
					return;
				}
				if (!ScaleRules.IsValid(scaleData.Scale) || Math.Abs(scaleData.Scale - 1f) <= 0.001f) return;
				bool enabled = scaleData.GetScalePartProperties();
				Module_JunkyardScale.ApplyFlightModuleFieldProperties(part, scaleData, enabled);
				Data_ResourceConverter? converterData = ModuleFieldScaling.GetSimulationResourceConverterData(__instance);
				if (converterData == null && __instance.DataModules != null && __instance.DataModules.TryGetByType<Data_ResourceConverter>(out Data_ResourceConverter liveConverterData)) converterData = liveConverterData;
				if (converterData != null) ModuleFieldScaling.ApplyToRuntimeDataObject(converterData, scaleData, scaleData.Scale, enabled, part.GlobalId.Guid, part.PartName + " (resource converter runtime)");
				if (converterData != null)
				{
					ModuleFieldScaling.RefreshResourceConverterRuntime(converterData, __instance, part.PartName);
					// OnUpdate rebuilds command rates from the cached ingredient/product lists.
					// Refresh them and submit the new rates immediately after converter startup.
					try { ResourceConverterSetResourceRatesMethod?.Invoke(__instance, null); }
					catch (Exception exception) { UnityEngine.Debug.LogWarning("[Junkyard Scaling] Could not refresh drill request rates on " + part.PartName + ": " + exception.GetBaseException().Message); }
				}
			}
			catch (Exception exception)
			{
				UnityEngine.Debug.LogWarning("[Junkyard Scaling] Resource converter post-start sync failed: " + exception.GetBaseException().Message);
			}
		}
	}
	[HarmonyPatch(typeof(Redux.Modules.PartComponentModule_Mine), "OnStart", new Type[] { typeof(double) })]
	internal static class FlightMineScaleAfterStartPatch
	{
		private static void Postfix(Redux.Modules.PartComponentModule_Mine __instance)
		{
			try
			{
				PartComponent? part = __instance?.Part;
				if (part == null) return;
				Data_JunkyardScale? scaleData = null;
				if (part.TryGetModule(typeof(PartComponentModule_JunkyardScale), out PartComponentModule? scaleModule) &&
					scaleModule?.DataModules != null &&
					scaleModule.DataModules.TryGetValue(typeof(Data_JunkyardScale), out ModuleData liveData) &&
					liveData is Data_JunkyardScale typedData)
				{
					scaleData = typedData;
				}
				else if (!FlightScalePersistence.TryGetState(part.GlobalId.Guid, part.PartName, out scaleData!))
				{
					return;
				}
				if (!ScaleRules.IsValid(scaleData.Scale) || Math.Abs(scaleData.Scale - 1f) <= 0.001f) return;
				bool enabled = scaleData.GetScalePartProperties();
				Module_JunkyardScale.ApplyFlightModuleFieldProperties(part, scaleData, enabled);
				Redux.Modules.Data_Mine? mineData = ModuleFieldScaling.GetSimulationMineData(__instance);
				bool directChanged = mineData != null && ModuleFieldScaling.ApplyToRuntimeDataObject(mineData, scaleData, scaleData.Scale, enabled, part.GlobalId.Guid, part.PartName + " (mine runtime)");
				if (directChanged && mineData != null) ModuleFieldScaling.RefreshMineRuntime(mineData, __instance, part.PartName);
			}
			catch (Exception exception)
			{
				UnityEngine.Debug.LogWarning("[Junkyard Scaling] Mine post-start sync failed: " + exception.GetBaseException().Message);
			}
		}
	}
	[HarmonyPatch(typeof(PartBehavior), "SyncTo")]
	internal static class FlightVisualPatch
	{
		private static void Postfix(PartBehavior __instance, PartComponent __0)
		{
			ApplyOrRetry(__instance, __0);
		}

		internal static void ApplyOrRetry(PartBehavior view, PartComponent? part)
		{
			bool visualApplied = Apply(view, part, out _);
			if (visualApplied && FlightScaleBridge.IsFlightMassApplied(part) && FlightScaleBridge.AreFlightResourcesApplied(part))
			{
				FlightVisualScaleRetry.Cancel(view);
			}
			else
			{
				FlightVisualScaleRetry.Ensure(view, part);
			}
		}

		internal static bool Apply(PartBehavior view, PartComponent? part, out float scale)
		{
			scale = 1f;
			if (view == null || part == null || view.ModelTransform == null)
			{
				return false;
			}
			try
			{
				if (TryResolveScale(part, out scale))
				{
					Transform modelTransform = view.ModelTransform;
					FlightVisualScale flightVisualScale = modelTransform.GetComponent<FlightVisualScale>();
					if (flightVisualScale == null)
					{
						flightVisualScale = modelTransform.gameObject.AddComponent<FlightVisualScale>();
					}
					flightVisualScale.Apply(scale);
					if (Math.Abs(scale - 1f) > 0.001f)
					{
						FlightScaleBridge.TryApplyViewEngine(view, part);
						FlightScaleBridge.TryApplyViewModuleProperties(view, part);
					}
					return true;
				}
			}
			catch (Exception ex)
			{
				UnityEngine.Debug.LogWarning("[Junkyard Scaling] Flight visual restore failed: " + ex);
			}
			return false;
		}
		private static bool TryResolveScale(PartComponent part, out float scale)
		{
			scale = 1f;
			if (FlightScaleBridge.TryRestore(part, out scale))
			{
				return true;
			}
			if (part.TryGetModule(typeof(PartComponentModule_JunkyardScale), out var foundModule) && foundModule?.DataModules != null && foundModule.DataModules.TryGetValue(typeof(Data_JunkyardScale), out var val) && val is Data_JunkyardScale data_JunkyardScale)
			{
				scale = data_JunkyardScale.Scale;
				if (ScaleRules.IsValid(scale))
				{
					double sizeMeters = data_JunkyardScale.BaseDimensionVersion >= 1 && data_JunkyardScale.BaseDimensionMeters > 0f
						? data_JunkyardScale.BaseDimensionMeters * scale
						: 0.0;
					ScalingCameraZoom.UpdatePartScale(part.GlobalId.Guid, scale, sizeMeters);
					if (Math.Abs(scale - 1f) > 0.001f) return true;
				}
			}
			if (FlightScalePersistence.TryGetState(part.GlobalId.Guid, part.PartName, out Data_JunkyardScale savedState))
			{
				scale = savedState.Scale;
				return ScaleRules.IsValid(scale);
			}
			// Resource capacity is not proof that this part was scaled. Never infer a scale
			// from tank capacities: variants, difficulty settings, and stale vessel state can
			// make untouched parts appear larger.
			return false;
		}
	}
	public sealed class FlightVisualScaleRetry : MonoBehaviour
	{
		private PartBehavior? view;

		private PartComponent? part;

		private int attemptsRemaining;

		private int framesUntilRetry;

		internal static void Ensure(PartBehavior view, PartComponent? part)
		{
			if (view == null || part == null) return;
			FlightVisualScaleRetry retry = view.GetComponent<FlightVisualScaleRetry>();
			if (retry == null) retry = view.gameObject.AddComponent<FlightVisualScaleRetry>();
			if (retry.view == null)
			{
				retry.view = view;
				retry.part = part;
				retry.attemptsRemaining = 600;
				retry.framesUntilRetry = 0;
			}
		}

		internal static void Cancel(PartBehavior view)
		{
			if (view == null) return;
			FlightVisualScaleRetry retry = view.GetComponent<FlightVisualScaleRetry>();
			if (retry != null) UnityEngine.Object.Destroy(retry);
		}

		private void LateUpdate()
		{
			if (view == null || part == null)
			{
				UnityEngine.Object.Destroy(this);
				return;
			}
			// Startup dependencies usually settle within a few frames. Retry at 6 Hz
			// instead of rebuilding restore state every rendered frame for up to 10 s.
			if (framesUntilRetry-- > 0) return;
			framesUntilRetry = 9;
			if (attemptsRemaining-- <= 0)
			{
				if (!FlightScaleBridge.AreFlightResourcesApplied(part))
				{
					UnityEngine.Debug.LogWarning("[Junkyard Scaling] Timed out waiting for flight resource restore part=" + part.PartName);
				}
				UnityEngine.Object.Destroy(this);
				return;
			}
			bool visualApplied = FlightVisualPatch.Apply(view, part, out float scale);
			if (visualApplied && FlightScaleBridge.IsFlightMassApplied(part) && FlightScaleBridge.AreFlightResourcesApplied(part))
			{
				ScalingLog.Debug("[Junkyard Scaling] Delayed flight visual, mass, and resource restore resolved part=" + part.PartName + " scale=" + scale + " framesRemaining=" + attemptsRemaining);
				UnityEngine.Object.Destroy(this);
			}
		}
	}
	public sealed class FlightVisualScale : MonoBehaviour
	{
		private Vector3 original;

		private bool captured;

		private float targetScale = 1f;

		internal void Apply(float scale)
		{
			bool firstApply = !captured;
			bool targetChanged = firstApply || Math.Abs(targetScale - scale) > 0.0001f;
			float previousScale = targetScale;
			bool hierarchyScaleChanged = firstApply
				? Math.Abs(scale - 1f) > 0.0001f
				: Math.Abs(previousScale - scale) > 0.0001f;
			if (firstApply)
			{
				original = transform.localScale;
				captured = true;
			}
			targetScale = scale;
			RefreshHierarchyScale();
			if (Math.Abs(targetScale - 1f) > 0.0001f || Math.Abs(previousScale - 1f) > 0.0001f)
			{
				PartLightRangeScale.Apply(transform, targetScale);
			}
			if (targetChanged)
			{
				if (hierarchyScaleChanged) RefreshDescendantScales(transform);
				ScalingLog.Debug("[Junkyard Scaling] Applied flight visual target=" + targetScale + " inherited=" + GetInheritedScale() + " local=" + transform.localScale);
			}
		}

		private static void RefreshDescendantScales(Transform parent)
		{
			for (int i = 0; i < parent.childCount; i++)
			{
				Transform child = parent.GetChild(i);
				FlightVisualScale childScale = child.GetComponent<FlightVisualScale>();
				if (childScale != null && childScale.captured)
				{
					childScale.RefreshHierarchyScale();
				}
				RefreshDescendantScales(child);
			}
		}

		private void RefreshHierarchyScale()
		{
			float inheritedScale = GetInheritedScale();
			float localMultiplier = targetScale / inheritedScale;
			Vector3 desired = original * localMultiplier;
			if ((transform.localScale - desired).sqrMagnitude > 1E-06f)
			{
				transform.localScale = desired;
			}
		}

		private float GetInheritedScale()
		{
			for (Transform ancestor = transform.parent; ancestor != null; ancestor = ancestor.parent)
			{
				FlightVisualScale flightVisualScale = ancestor.GetComponent<FlightVisualScale>();
				if (flightVisualScale != null && flightVisualScale.captured && ScaleRules.IsValid(flightVisualScale.targetScale))
				{
					return flightVisualScale.targetScale;
				}
			}
			return 1f;
		}
	}
	internal static class PartLightRangeScale
	{
		private sealed class State
		{
			internal readonly Light[] Lights;
			internal readonly float[] OriginalRanges;
			internal float AppliedScale = float.NaN;

			internal State(Transform root)
			{
				List<Light> lights = new List<Light>();
				HashSet<Light> uniqueLights = new HashSet<Light>();
				foreach (Light light in root.GetComponentsInChildren<Light>(includeInactive: true))
				{
					if (light != null && uniqueLights.Add(light)) lights.Add(light);
				}
				Module_Light[] lightModules = root.GetComponentsInChildren<Module_Light>(includeInactive: true);
			foreach (Module_Light lightModule in lightModules)
			{
					if (lightModule?.kspLights == null) continue;
					foreach (KSPLight kspLight in lightModule.kspLights)
					{
						if (kspLight.light != null && uniqueLights.Add(kspLight.light)) lights.Add(kspLight.light);
					}
				}
				foreach (Module_Light lightModule in root.GetComponentsInParent<Module_Light>(includeInactive: true))
				{
					if (lightModule?.kspLights == null) continue;
					foreach (KSPLight kspLight in lightModule.kspLights)
					{
						if (kspLight.light != null && uniqueLights.Add(kspLight.light)) lights.Add(kspLight.light);
					}
				}
				Lights = lights.ToArray();
				OriginalRanges = new float[Lights.Length];
				for (int i = 0; i < Lights.Length; i++)
				{
					OriginalRanges[i] = Lights[i] != null ? Lights[i].range : 0f;
				}
			}
		}

		private static readonly ConditionalWeakTable<Transform, State> States = new ConditionalWeakTable<Transform, State>();

		internal static void Apply(Transform root, float scale)
		{
			if (root == null || !ScaleRules.IsValid(scale)) return;
			if (Math.Abs(scale - 1f) < 0.001f && !States.TryGetValue(root, out _)) return;
			State state = States.GetValue(root, static key => new State(key));
			if (state.Lights.Length == 0 || (!float.IsNaN(state.AppliedScale) && Math.Abs(state.AppliedScale - scale) < 0.001f)) return;
			for (int i = 0; i < state.Lights.Length; i++)
			{
				Light light = state.Lights[i];
				if (light != null) light.range = state.OriginalRanges[i] * scale;
			}
			state.AppliedScale = scale;
			ScalingLog.Debug("[Junkyard Scaling] Scaled light cast distance scale=" + scale + " lights=" + state.Lights.Length + " root=" + root.name);
		}
	}
	[HarmonyPatch(typeof(PartBehavior), "Start")]
	internal static class FlightVisualStartPatch
	{
		private static void Postfix(PartBehavior __instance)
		{
			FlightVisualPatch.ApplyOrRetry(__instance, __instance.Model);
		}
	}
	[HarmonyPatch(typeof(PartBehavior), "SetInitialized")]
	internal static class FlightVisualInitializedPatch
	{
		private static void Postfix(PartBehavior __instance)
		{
			FlightVisualPatch.ApplyOrRetry(__instance, __instance.Model);
		}
	}
	[HarmonyPatch(typeof(ObjectComponent), "OnStart")]
	internal static class FlightResourcesStartPatch
	{
		private static void Postfix(ObjectComponent __instance)
		{
			if (!(__instance is PartComponent part))
			{
				return;
			}
			try
			{
				FlightScaleBridge.TryRestore(part, out var _);
			}
			catch (Exception ex)
			{
				UnityEngine.Debug.LogWarning("[Junkyard Scaling] Local resource restore failed: " + ex.Message);
			}
		}
	}
	public sealed class GeometryScale
	{
		private readonly GeometryScaleOwner owner;

		public GeometryScale(Transform root)
		{
			owner = root.GetComponent<GeometryScaleOwner>();
			if (owner == null)
			{
				owner = root.gameObject.AddComponent<GeometryScaleOwner>();
			}
			owner.Capture(root);
		}

		public void Bind(ObjectAssemblyPart part)
		{
			owner.Bind(part);
		}

		public void Apply(double scale)
		{
			if (owner != null)
			{
				owner.Apply((float)new ScaleRules(scale).Linear);
			}
		}

		public void Reset()
		{
			Apply(1.0);
		}

		public static Vector3 ScaleNodePosition(Vector3 originalPosition, double scale)
		{
			return originalPosition * (float)new ScaleRules(scale).Linear;
		}
	}
	public sealed class GeometryScaleOwner : MonoBehaviour
	{
		private Transform? root;

		private Vector3 originalLocalScale = Vector3.one;

		internal ObjectAssemblyPart? Part;

		internal void Capture(Transform t)
		{
			if (!(root != null))
			{
				root = t;
				originalLocalScale = t.localScale;
			}
		}

		internal void Bind(ObjectAssemblyPart part)
		{
			Part = part;
		}

		internal void Apply(float value)
		{
			if (!(root == null))
			{
				if (Part != null && Part.TryGetModule<Module_JunkyardScale>(out var module) && module != null)
				{
					ApplyPartScale(module);
					ScaleHierarchy.ApplyDescendantLocalScales(Part);
				}
				else
				{
					root.localScale = Vector3.one * value;
					PartLightRangeScale.Apply(root, value);
				}
			}
		}

		private void ApplyPartScale(Module_JunkyardScale module)
		{
			if (root == null || Part == null)
			{
				return;
			}
			ScaleHierarchy.ApplyParentHierarchy(Part);
			ScaleHierarchy.ApplyLocalScale(Part);
			float effectiveScale = ScaleHierarchy.GetEffectiveScale(Part);
			if (IsUsable(effectiveScale)) PartLightRangeScale.Apply(root, effectiveScale);
			Transform partTransform = Part.PartTransform;
			if (partTransform == null || (object)root == partTransform || root.IsChildOf(partTransform))
			{
				return;
			}
			if (IsUsable(effectiveScale))
			{
				Vector3 vector = Vector3.Scale(originalLocalScale, LocalScaleForWorld(root, effectiveScale));
				if ((root.localScale - vector).sqrMagnitude > 0.0001f)
				{
					root.localScale = vector;
				}
			}
		}

		internal static Vector3 LocalScaleForWorld(Transform transform, float worldScale)
		{
			Vector3 vector = ((transform.parent != null) ? transform.parent.lossyScale : Vector3.one);
			float num = ((Mathf.Abs(vector.x) > 0.001f) ? vector.x : 1f);
			float num2 = ((Mathf.Abs(vector.y) > 0.001f) ? vector.y : 1f);
			float num3 = ((Mathf.Abs(vector.z) > 0.001f) ? vector.z : 1f);
			return new Vector3(worldScale / num, worldScale / num2, worldScale / num3);
		}

		private static bool IsUsable(float value) => ScaleRules.IsValid(value);
	}
	[HarmonyPatch(typeof(ObjectAssemblyBuilderFileIO), "CollectSinglePart")]
	internal static class LaunchStatePatch
	{
		private static void Postfix(IObjectAssemblyPart __0, List<SerializedPart> __1, bool __result)
		{
			if (!__result || __1 == null || __1.Count == 0 || !(__0 is ObjectAssemblyPart objectAssemblyPart) || !objectAssemblyPart.TryGetModule<Module_JunkyardScale>(out var module) || module == null)
			{
				return;
			}
			Data_JunkyardScale scaleData = module.ScaleData;
			float effectiveScale = ScaleHierarchy.GetEffectiveScale(objectAssemblyPart);
			// Save this part's target size, not the scale inherited from its parent.
			float targetScale = scaleData.Scale;
			if (float.IsNaN(targetScale) || float.IsInfinity(targetScale) || !ScaleRules.IsValid(targetScale))
			{
				targetScale = effectiveScale;
			}
			if (float.IsNaN(targetScale) || float.IsInfinity(targetScale) || !ScaleRules.IsValid(targetScale))
			{
				return;
			}
			try
			{
				SerializedPart serializedPart = __1[__1.Count - 1];
				Data_JunkyardScale serializedScale = new Data_JunkyardScale();
				serializedScale.Copy(scaleData);
				serializedScale.Scale = targetScale;
				serializedScale.HasSavedAttachmentOffset = false;
				serializedScale.SavedAttachmentOffsetUsesNode = false;
				serializedScale.SavedAttachmentOffset = Vector3.zero;
				if (objectAssemblyPart.ParentPart is ObjectAssemblyPart offsetParent && objectAssemblyPart.PartTransform != null && offsetParent.PartTransform != null)
				{
					IObjectAssemblyPartNode parentNode = objectAssemblyPart.ParentNodeConnectedToMe;
					Vector3 anchorPosition = offsetParent.WorldPosition;
					if (parentNode != null && parentNode.NodeTransform != null)
					{
						anchorPosition = parentNode.WorldPosition;
						serializedScale.SavedAttachmentOffsetUsesNode = true;
					}
					serializedScale.SavedAttachmentOffset = Quaternion.Inverse(offsetParent.PartTransform.rotation) * (objectAssemblyPart.WorldPosition - anchorPosition);
					serializedScale.HasSavedAttachmentOffset = true;
				}
				FlightScaleBridge.Remember(serializedPart.PartGuid.Guid, serializedScale, objectAssemblyPart.PartName);
				if (Math.Abs(targetScale - 1f) < 0.001f && Math.Abs(effectiveScale - 1f) < 0.001f && !serializedScale.HasSavedAttachmentOffset)
				{
					return;
				}
				if (serializedPart.PartModulesState == null)
				{
					serializedPart.PartModulesState = new List<SerializedPartModule>();
				}
				serializedPart.PartModulesState.RemoveAll((SerializedPartModule m) => m.BehaviourType == typeof(Module_JunkyardScale));
				SerializedPartModule serializedModule = new SerializedPartModule(module, cloneModuleData: true);
				serializedModule.ModuleData = new List<SerializedModuleData>
				{
					SerializedModuleData.Snapshot(serializedScale)
				};
				serializedPart.PartModulesState.Add(serializedModule);
				PartState partState = serializedPart.partState;
				ref Dictionary<string, ContainedResourceState> resources = ref partState.resources;
				if (resources == null)
				{
					resources = new Dictionary<string, ContainedResourceState>();
				}
				double volume = scaleData.GetScalePartProperties() ? new ScaleRules(targetScale).Volume : 1.0;
				if (scaleData.Resources != null)
				{
					foreach (Data_JunkyardScale.ResourceBaseline resource in scaleData.Resources)
					{
						double num2 = resource.Capacity * volume;
						double num3 = 1.0;
						if (partState.resources.TryGetValue(resource.Name, out var value) && value.capacityUnits > 0.0)
						{
							num3 = Math.Max(0.0, Math.Min(1.0, value.storedUnits / value.capacityUnits));
						}
						partState.resources[resource.Name] = new ContainedResourceState
						{
							name = resource.Name,
							capacityUnits = num2,
							storedUnits = num2 * num3
						};
					}
				}
				serializedPart.partState = partState;
				ScalingLog.Debug("[Junkyard Scaling] Captured assembly target=" + targetScale + " effectiveScale=" + effectiveScale + " localScale=" + scaleData.GetVisualScale() + " part=" + objectAssemblyPart.PartName + " parent=" + (objectAssemblyPart.ParentPart?.PartName ?? "<none>") + " savedAttachmentOffset=" + serializedScale.HasSavedAttachmentOffset + " offset=" + serializedScale.SavedAttachmentOffset + " nodeOffset=" + serializedScale.SavedAttachmentOffsetUsesNode + " resources=" + (scaleData.Resources?.Count ?? 0));
			}
			catch (Exception ex)
			{
				UnityEngine.Debug.LogWarning("[Junkyard Scaling] Launch capture failed: " + ex);
			}
		}
	}
	public class Module_JunkyardScale : PartBehaviourModule
	{
		private TankPhysicalSnapshot? physicalBaseline;

		private bool visualApplied;

		private float flightPropertiesScale = float.NaN;

		private static readonly FieldInfo? DecoupleDataField = typeof(Module_Decouple).GetField("_dataDecouple", BindingFlags.Instance | BindingFlags.NonPublic);

		private static readonly FieldInfo? EngineSimulationDataField = typeof(PartComponentModule_Engine).GetField("dataEngine", BindingFlags.Instance | BindingFlags.NonPublic);

		private static readonly FieldInfo? SolarPanelBehaviourDataField = typeof(Module_SolarPanel).GetField("dataSolarPanel", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);

		private static readonly FieldInfo? ResourceConverterBehaviourDataField = typeof(Module_ResourceConverter).GetField("_dataResourceConverter", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);

		private static readonly FieldInfo? SolarPanelSimulationDataField = typeof(PartComponentModule_SolarPanel).GetField("dataSolarPanel", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);

		private static readonly FieldInfo? ObjectAssemblyPartMassField = typeof(ObjectAssemblyPart).GetField("mass", BindingFlags.Instance | BindingFlags.NonPublic);

		private static readonly FieldInfo? ObjectAssemblyPartMassModifierField = typeof(ObjectAssemblyPart).GetField("massModifyAmount", BindingFlags.Instance | BindingFlags.NonPublic);

		private static readonly MethodInfo EngineModeCloneMethod = typeof(object).GetMethod("MemberwiseClone", BindingFlags.Instance | BindingFlags.NonPublic)!;

		private static readonly PropertyInfo? ModuleDataBoundEntityManagerProperty = typeof(ModuleData).GetProperty("BoundEntityManager", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);

		private static readonly PropertyInfo? ModuleDataIsEntityWorldCreatedProperty = typeof(ModuleData).GetProperty("IsEntityWorldCreated", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);

		public override Type PartComponentModuleType => typeof(PartComponentModule_JunkyardScale);

		public Data_JunkyardScale ScaleData => (Data_JunkyardScale)DataModules[typeof(Data_JunkyardScale)];

		internal void ApplyFlightProperties(PartComponent simulationPart)
		{
			float scale = ScaleData.Scale;
			if (!ScaleRules.IsValid(scale) || (!float.IsNaN(flightPropertiesScale) && Math.Abs(flightPropertiesScale - scale) < 0.001f)) return;
			bool enabled = ScaleData.GetScalePartProperties();
			try
			{
				ApplyFlightStructuralProperties(simulationPart, ScaleData, enabled);
				SynchronizeScaledPartModuleData(null, simulationPart.PartData, scale, enabled);
				ApplyFlightEngineProperties(simulationPart, ScaleData, enabled);
				ApplyFlightSolarPanelProperties(simulationPart, ScaleData, enabled);
				ApplyFlightModuleFieldProperties(simulationPart, ScaleData, enabled);
				flightPropertiesScale = scale;
				ScalingLog.Debug("[Junkyard Scaling] Applied flight behaviour properties part=" + simulationPart.PartName + " scale=" + scale + " propertyScaling=" + enabled);
			}
			catch (Exception exception)
			{
				UnityEngine.Debug.LogWarning("[Junkyard Scaling] Flight behaviour property sync failed for " + simulationPart.PartName + ": " + exception.GetBaseException().Message);
			}
		}

		public void SetScale(double scale, ObjectAssemblyPart? target = null)
		{
			SetScale(scale, target, updateVisualScale: true);
		}

		internal static bool NeedsGeometryRestore(Data_JunkyardScale scaleData)
		{
			return Math.Abs(scaleData.Scale - 1f) > 0.001f ||
				Math.Abs(scaleData.GetVisualScale() - 1f) > 0.001f ||
				(ScaleRules.IsValid(scaleData.DetachedWorldScale) && Math.Abs(scaleData.DetachedWorldScale - 1f) > 0.001f);
		}

		private void SetScale(double scale, ObjectAssemblyPart? target, bool updateVisualScale)
		{
			ScaleRules scaleRules = new ScaleRules(scale);
			if ((object)target == null)
			{
				target = OABPart as ObjectAssemblyPart;
			}
			float scale2 = ScaleData.Scale;
			bool scalePartProperties = ScaleData.GetScalePartProperties();
			PartCore partCore = gameObject.GetComponent<CorePartData>()?.Core;
			if (partCore?.data != null && physicalBaseline == null)
			{
				physicalBaseline = new TankPhysicalSnapshot(partCore.data);
			}
			CaptureModulePropertyBaselines(target, physicalBaseline);
			if (physicalBaseline != null && ScaleData.OriginalDryMass <= 0.0 && physicalBaseline.OriginalMass > 0.0)
			{
				ScaleData.OriginalDryMass = physicalBaseline.OriginalMass;
				SynchronizeSerializedData(target);
			}
			ResourceDefinitionDatabase resourceDefinitionDatabase = GameManager.Instance?.Game?.ResourceDefinitionDatabase;
			IResourceContainer resourceContainer = target?.Container;
			if (resourceContainer != null && resourceDefinitionDatabase != null)
			{
				try
				{
					Data_JunkyardScale scaleData = ScaleData;
					if (scaleData.Resources == null)
					{
						scaleData.Resources = new List<Data_JunkyardScale.ResourceBaseline>();
					}
					double volume = new ScaleRules((ScaleRules.IsValid(scale2)) ? scale2 : 1f).Volume;
					foreach (ResourceDefinitionID item in resourceContainer)
					{
						try
						{
							string name = resourceDefinitionDatabase.GetResourceNameFromID(item);
							double resourceCapacityUnits = resourceContainer.GetResourceCapacityUnits(item);
							if (!string.IsNullOrEmpty(name) && resourceCapacityUnits > 0.0 && !scaleData.Resources.Exists((Data_JunkyardScale.ResourceBaseline r) => r.Name == name))
							{
								scaleData.Resources.Add(new Data_JunkyardScale.ResourceBaseline
								{
									Name = name,
									Capacity = resourceCapacityUnits / volume
								});
							}
						}
						catch (Exception exception)
						{
							ScalingLog.Debug("[Junkyard Scaling] Could not capture resource capacity for " + (target?.PartName ?? gameObject.name) + ": " + exception.GetBaseException().Message);
						}
					}
					foreach (Data_JunkyardScale.ResourceBaseline resource in scaleData.Resources)
					{
						try
						{
							ResourceDefinitionID resourceIDFromName = resourceDefinitionDatabase.GetResourceIDFromName(resource.Name);
							if (resourceDefinitionDatabase.IsValidResourceID(resourceIDFromName) && !(resource.Capacity < 0.0))
							{
								double resourceCapacityUnits2 = resourceContainer.GetResourceCapacityUnits(resourceIDFromName);
								double resourceStoredUnits = resourceContainer.GetResourceStoredUnits(resourceIDFromName);
								double fillRatio = resourceCapacityUnits2 > 0.0 ? Math.Max(0.0, Math.Min(1.0, resourceStoredUnits / resourceCapacityUnits2)) : 1.0;
								double scaledCapacity = resource.Capacity * (scalePartProperties ? scaleRules.Volume : 1.0);
								resourceContainer.SetResourceCapacity(resourceIDFromName, scaledCapacity);
								resourceContainer.SetResourceStoredUnits(resourceIDFromName, scaledCapacity * fillRatio);
							}
						}
						catch (Exception exception)
						{
							// Some game resource containers reject extremely large capacities. Keep that
							// limitation from aborting SetScale before it reaches the visual geometry pass.
							ScalingLog.Debug("[Junkyard Scaling] Could not update resource capacity for " + (target?.PartName ?? gameObject.name) + " resource=" + resource.Name + ": " + exception.GetBaseException().Message);
						}
					}
				}
				catch (Exception exception)
				{
					// Resource storage is an optional property pass; never let it block part geometry scaling.
					ScalingLog.Debug("[Junkyard Scaling] Resource storage update skipped for " + (target?.PartName ?? gameObject.name) + ": " + exception.GetBaseException().Message);
				}
			}
			ScaleData.Scale = (float)scaleRules.Linear;
			if (updateVisualScale)
			{
				float num3 = (float)scaleRules.Linear;
				if (target != null)
				{
					float inheritedScale = ScaleHierarchy.GetInheritedScale(target);
					if (ScaleRules.IsValid(inheritedScale))
					{
						num3 /= Math.Abs(inheritedScale);
					}
				}
				ScaleData.SetVisualScale(num3);
			}
			if ((object)target != null)
			{
				ObjectAssemblyPart objectAssemblyPart = target;
				if (objectAssemblyPart.RawPartModules != null)
				{
					SynchronizeSerializedData(objectAssemblyPart);
				}
			}
			if (partCore != null && partCore.data != null)
			{
				if (physicalBaseline == null) physicalBaseline = new TankPhysicalSnapshot(partCore.data);
				object? simulationPart = part?.SimObjectComponent;
				double dryMassModifier = 0.0;
				double nonDryPhysicsMass = 0.0;
				if (simulationPart != null)
				{
					ReadFlightMassOffsets(simulationPart, partCore.data.mass, out dryMassModifier, out nonDryPhysicsMass);
				}
				partCore.data = physicalBaseline.CreateOwnedDefinition(scale, scalePartProperties, ScaleData);
				SynchronizeScaledPartModuleData(target, partCore.data, scale, scalePartProperties);
				target?.UpdateMassValues();
				if (target != null)
				{
					WriteObjectAssemblyDryMass(target, partCore.data.mass, ScaleData.GetBoundManager());
					WriteObjectAssemblyStructuralProperties(target, partCore.data, ScaleData.GetBoundManager());
				}
				if (simulationPart != null)
				{
					WriteFlightMass(simulationPart, partCore.data.mass, dryMassModifier, nonDryPhysicsMass, partCore.data);
				}
				SynchronizeSerializedData(target);
				ScalingLog.Debug("[Junkyard Scaling] Property apply part=" + (target?.PartName ?? gameObject.name) + " scale=" + scaleRules.Linear + " enabled=" + scalePartProperties + " originalDryMass=" + ScaleData.OriginalDryMass + " definitionMass=" + partCore.data.mass + " oabDryMass=" + (target?.DryMass.ToString() ?? "<flight>") + " flightDryMass=" + (simulationPart != null ? GetFlightDryMass(simulationPart) : "<oab>"));
			}
		}

		private void CaptureModulePropertyBaselines(ObjectAssemblyPart? target, TankPhysicalSnapshot? baseline)
		{
			bool captured = false;
			if (ScaleData.StructuralBaselineVersion < 1 && baseline != null)
			{
				ScaleData.CrashToleranceBaseline = (float)baseline.OriginalCrashTolerance;
				ScaleData.BreakingForceBaseline = baseline.OriginalBreakingForce;
				ScaleData.BreakingTorqueBaseline = baseline.OriginalBreakingTorque;
				ScaleData.StructuralBaselineVersion = 1;
				captured = true;
				ScalingLog.Debug("[Junkyard Scaling] Captured structural baseline part=" + (target?.PartName ?? gameObject.name) + " crashTolerance=" + ScaleData.CrashToleranceBaseline + " breakingForce=" + ScaleData.BreakingForceBaseline + " breakingTorque=" + ScaleData.BreakingTorqueBaseline);
			}
			Module_Engine? engineModule = GetEngineModule(target);
			Data_Engine? engineData = GetEngineData(engineModule);
			if (ScaleData.EngineThrustBaselineVersion < 1 && engineData?.engineModes != null && engineData.engineModes.Length > 0)
			{
				int modeCount = engineData.engineModes.Length;
				ScaleData.EngineThrustModeIds = new string[modeCount];
				ScaleData.EngineMinThrustBaseline = new float[modeCount];
				ScaleData.EngineMaxThrustBaseline = new float[modeCount];
				for (int i = 0; i < modeCount; i++)
				{
					Data_Engine.EngineMode? mode = engineData.engineModes[i];
					ScaleData.EngineThrustModeIds[i] = mode?.engineID ?? string.Empty;
					ScaleData.EngineMinThrustBaseline[i] = mode?.minThrust ?? 0f;
					ScaleData.EngineMaxThrustBaseline[i] = mode?.maxThrust ?? 0f;
				}
				ScaleData.EngineThrustBaselineVersion = 1;
				captured = true;
				ScalingLog.Debug("[Junkyard Scaling] Captured engine thrust baseline part=" + (target?.PartName ?? gameObject.name) + " modes=" + modeCount);
			}
			else if (engineModule != null && (engineData?.engineModes == null || engineData.engineModes.Length == 0))
			{
				UnityEngine.Debug.LogWarning("[Junkyard Scaling] Engine module is present but has no engine mode data yet on " + (target?.PartName ?? gameObject.name));
			}
			if (ScaleData.EngineFuelFlowBaselineVersion < 1 && engineData != null)
			{
				ScaleData.EngineMinFuelFlowBaseline = engineData.MinFuelFlow;
				ScaleData.EngineMaxFuelFlowBaseline = engineData.MaxFuelFlow;
				ScaleData.EngineFuelFlowBaselineVersion = 1;
				captured = true;
				ScalingLog.Debug("[Junkyard Scaling] Captured engine fuel-flow baseline part=" + (target?.PartName ?? gameObject.name) + " min/max=" + engineData.MinFuelFlow + "/" + engineData.MaxFuelFlow);
			}

			Module_Decouple? decoupleModule = GetDecoupleModule(target);
			Data_Decouple? decoupleData = GetDecoupleData(decoupleModule);
			if (ScaleData.DecouplerImpulseBaselineVersion < 1 && decoupleData != null)
			{
				float impulse = decoupleData.EjectionImpulse.GetValue();
				if (float.IsNaN(impulse) || float.IsInfinity(impulse) || impulse <= 0f) impulse = decoupleData.ejectionForce;
				ScaleData.DecouplerEjectionForceBaseline = decoupleData.ejectionForce;
				ScaleData.DecouplerImpulseBaseline = impulse;
				ScaleData.DecouplerImpulseBaselineVersion = 1;
				captured = true;
				ScalingLog.Debug("[Junkyard Scaling] Captured decoupler baseline part=" + (target?.PartName ?? gameObject.name) + " ejectionForce=" + decoupleData.ejectionForce + " impulse=" + impulse);
			}
			else if (decoupleModule != null && decoupleData == null)
			{
				UnityEngine.Debug.LogWarning("[Junkyard Scaling] Decoupler module is present but has no data module yet on " + (target?.PartName ?? gameObject.name));
			}

			Module_SolarPanel? solarPanelModule = GetSolarPanelModule(target);
			Data_SolarPanel? solarPanelData = GetSolarPanelData(solarPanelModule);
			if (ScaleData.SolarPanelEfficiencyBaselineVersion < 1 && solarPanelData != null)
			{
				ScaleData.SolarPanelEfficiencyBaseline = solarPanelData.EfficiencyMultiplier;
				ScaleData.SolarPanelEfficiencyBaselineVersion = 1;
				captured = true;
				ScalingLog.Debug("[Junkyard Scaling] Captured solar panel generation baseline part=" + (target?.PartName ?? gameObject.name) + " efficiency=" + ScaleData.SolarPanelEfficiencyBaseline);
			}

			// Add newly supported module baselines even when this craft already has an
			// older baseline version. Pre-drill-scaling saves can have version 2 set while
			// containing no resource-converter rates.
			if (ScaleData.ModuleFieldBaselines == null) ScaleData.ModuleFieldBaselines = new List<Data_JunkyardScale.ModuleFieldBaseline>();
			int moduleFields = baseline?.CaptureModuleFieldBaselines(ScaleData) ?? 0;
			List<SerializedPartModule>? rawModules = target?.RawPartModules;
			moduleFields += ModuleFieldScaling.Capture(rawModules, ScaleData.ModuleFieldBaselines);
			Module_ResourceConverter? converterModule = GetResourceConverterModule(target);
			Data_ResourceConverter? converterData = GetResourceConverterData(converterModule);
			if (converterData != null)
			{
				int previousBaselineCount = ScaleData.ModuleFieldBaselines.Count;
				ModuleFieldScaling.CaptureRuntimeDataObject(converterData, ScaleData, target?.GlobalId.Guid ?? Guid.Empty, target?.PartName ?? gameObject.name);
				moduleFields += ScaleData.ModuleFieldBaselines.Count - previousBaselineCount;
			}
			if (moduleFields > 0)
			{
				ScaleData.ModuleFieldBaselineVersion = Math.Max(ScaleData.ModuleFieldBaselineVersion, 2);
				captured = true;
				ScalingLog.Debug("[Junkyard Scaling] Added SDK module-field baselines part=" + (target?.PartName ?? gameObject.name) + " newFields=" + moduleFields + " totalFields=" + ScaleData.ModuleFieldBaselines.Count);
			}
			else if (rawModules != null)
			{
				ScaleData.ModuleFieldBaselineVersion = Math.Max(ScaleData.ModuleFieldBaselineVersion, 2);
			}

			if (captured) SynchronizeSerializedData(target);
		}

		private static void ReadFlightMassOffsets(object partComponent, double previousDefinitionMass, out double dryMassModifier, out double nonDryPhysicsMass)
		{
			dryMassModifier = 0.0;
			nonDryPhysicsMass = 0.0;
			try
			{
				PropertyInfo? dataProperty = partComponent.GetType().GetProperty("Data", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
				object? data = dataProperty?.GetValue(partComponent);
				if (data == null) return;
				FieldInfo? dryMassField = data.GetType().GetField("DryMass", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
				FieldInfo? physicsMassField = data.GetType().GetField("PhysicsMass", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
				if (dryMassField == null || physicsMassField == null) return;
				double previousDryMass = Convert.ToDouble(dryMassField.GetValue(data));
				double previousPhysicsMass = Convert.ToDouble(physicsMassField.GetValue(data));
				dryMassModifier = previousDryMass - previousDefinitionMass;
				nonDryPhysicsMass = previousPhysicsMass - previousDryMass;
			}
			catch (Exception exception)
			{
				UnityEngine.Debug.LogWarning("[Junkyard Scaling] Could not read flight mass state: " + exception.GetBaseException().Message);
			}
		}

		private static void WriteFlightMass(object partComponent, double newDefinitionMass, double dryMassModifier, double nonDryPhysicsMass, PartData scaledDefinition)
		{
			try
			{
				PropertyInfo? dataProperty = partComponent.GetType().GetProperty("Data", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
				object? data = dataProperty?.GetValue(partComponent);
				if (data == null || dataProperty?.CanWrite != true) return;
				FieldInfo? dryMassField = data.GetType().GetField("DryMass", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
				FieldInfo? physicsMassField = data.GetType().GetField("PhysicsMass", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
				if (dryMassField == null || physicsMassField == null) return;
				double scaledDryMass = newDefinitionMass + dryMassModifier;
				dryMassField.SetValue(data, Convert.ChangeType(scaledDryMass, dryMassField.FieldType));
				physicsMassField.SetValue(data, Convert.ChangeType(scaledDryMass + nonDryPhysicsMass, physicsMassField.FieldType));
				FieldInfo? crashToleranceField = data.GetType().GetField("CrashTolerance", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
				FieldInfo? breakingForceField = data.GetType().GetField("BreakingForce", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
				FieldInfo? breakingTorqueField = data.GetType().GetField("BreakingTorque", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
				if (crashToleranceField != null) crashToleranceField.SetValue(data, Convert.ChangeType(scaledDefinition.crashTolerance, crashToleranceField.FieldType));
				if (breakingForceField != null) breakingForceField.SetValue(data, Convert.ChangeType(scaledDefinition.breakingForce, breakingForceField.FieldType));
				if (breakingTorqueField != null) breakingTorqueField.SetValue(data, Convert.ChangeType(scaledDefinition.breakingTorque, breakingTorqueField.FieldType));
				dataProperty.SetValue(partComponent, data);
			}
			catch (Exception exception)
			{
				UnityEngine.Debug.LogWarning("[Junkyard Scaling] Could not write flight mass state: " + exception.GetBaseException().Message);
			}
		}

		private static void WriteObjectAssemblyDryMass(ObjectAssemblyPart target, double definitionMass, EntityManager manager)
		{
			try
			{
				double modifierMass = ObjectAssemblyPartMassModifierField != null ? Convert.ToDouble(ObjectAssemblyPartMassModifierField.GetValue(target)) : 0.0;
				double scaledDryMass = definitionMass + modifierMass;
				if (ObjectAssemblyPartMassField == null)
				{
					UnityEngine.Debug.LogWarning("[Junkyard Scaling] Could not locate ObjectAssemblyPart dry-mass field for " + target.PartName);
					return;
				}
				ObjectAssemblyPartMassField.SetValue(target, Convert.ChangeType(scaledDryMass, ObjectAssemblyPartMassField.FieldType));

				if (manager.Exists(target.Entity) && manager.HasComponent<Redux.Ecs.Components.PartComponentData>(target.Entity))
				{
					Redux.Ecs.Components.PartComponentData data = manager.GetComponentData<Redux.Ecs.Components.PartComponentData>(target.Entity);
					FieldInfo? dryMassField = data.GetType().GetField("DryMass", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
					FieldInfo? physicsMassField = data.GetType().GetField("PhysicsMass", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
					if (dryMassField != null && physicsMassField != null)
					{
						double previousDryMass = Convert.ToDouble(dryMassField.GetValue(data));
						double previousPhysicsMass = Convert.ToDouble(physicsMassField.GetValue(data));
						double nonDryMass = previousPhysicsMass - previousDryMass;
						dryMassField.SetValue(data, Convert.ChangeType(scaledDryMass, dryMassField.FieldType));
						physicsMassField.SetValue(data, Convert.ChangeType(scaledDryMass + nonDryMass, physicsMassField.FieldType));
						manager.SetComponentData(target.Entity, data);
					}
				}

				MessageCenter? messages = GameManager.Instance?.Game?.Messages;
				AssemblyMassChangedMessage? message = messages?.CreateMessage<AssemblyMassChangedMessage>();
				if (message != null)
				{
					message.ObjectAssembly = target.Assembly;
					message.WetMass = target.WetMass;
					message.DryMass = target.DryMass;
					message.ResourceMass = target.ResourceMass;
					messages!.Publish(message);
				}
			}
			catch (Exception exception)
			{
				UnityEngine.Debug.LogWarning("[Junkyard Scaling] Could not update OAB dry mass for " + target.PartName + ": " + exception.GetBaseException().Message);
			}
		}

		private static void WriteObjectAssemblyStructuralProperties(ObjectAssemblyPart target, PartData scaledDefinition, EntityManager manager)
		{
			try
			{
				if (!manager.Exists(target.Entity) || !manager.HasComponent<Redux.Ecs.Components.PartComponentData>(target.Entity)) return;
				Redux.Ecs.Components.PartComponentData data = manager.GetComponentData<Redux.Ecs.Components.PartComponentData>(target.Entity);
				data.CrashTolerance = (float)scaledDefinition.crashTolerance;
				data.BreakingForce = scaledDefinition.breakingForce;
				data.BreakingTorque = scaledDefinition.breakingTorque;
				manager.SetComponentData(target.Entity, data);
				ScalingLog.Debug("[Junkyard Scaling] Applied OAB structural properties part=" + target.PartName + " crashTolerance=" + data.CrashTolerance + " breakingForce=" + data.BreakingForce + " breakingTorque=" + data.BreakingTorque);
			}
			catch (Exception exception)
			{
				UnityEngine.Debug.LogWarning("[Junkyard Scaling] Could not update OAB structural properties for " + target.PartName + ": " + exception.GetBaseException().Message);
			}
		}

		private static string GetFlightDryMass(object partComponent)
		{
			try
			{
				PropertyInfo? dataProperty = partComponent.GetType().GetProperty("Data", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
				object? data = dataProperty?.GetValue(partComponent);
				FieldInfo? dryMassField = data?.GetType().GetField("DryMass", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
				return dryMassField != null && data != null ? Convert.ToString(dryMassField.GetValue(data)) ?? "<unknown>" : "<unavailable>";
			}
			catch
			{
				return "<unavailable>";
			}
		}

		private Module_Engine? GetEngineModule(ObjectAssemblyPart? target)
		{
			if (target != null && target.TryGetModule<Module_Engine>(out Module_Engine found) && found != null) return found;
			return gameObject.GetComponent<Module_Engine>();
		}

		private Module_Decouple? GetDecoupleModule(ObjectAssemblyPart? target)
		{
			if (target != null && target.TryGetModule<Module_Decouple>(out Module_Decouple found) && found != null) return found;
			return gameObject.GetComponent<Module_Decouple>();
		}

		private Module_SolarPanel? GetSolarPanelModule(ObjectAssemblyPart? target)
		{
			if (target != null && target.TryGetModule<Module_SolarPanel>(out Module_SolarPanel found) && found != null) return found;
			return gameObject.GetComponent<Module_SolarPanel>();
		}

		private Module_ResourceConverter? GetResourceConverterModule(ObjectAssemblyPart? target)
		{
			if (target != null && target.TryGetModule<Module_ResourceConverter>(out Module_ResourceConverter found) && found != null) return found;
			return gameObject.GetComponent<Module_ResourceConverter>();
		}

		private static Data_ResourceConverter? GetResourceConverterData(Module_ResourceConverter? module)
		{
			if (module == null) return null;
			Data_ResourceConverter? liveData = ResourceConverterBehaviourDataField?.GetValue(module) as Data_ResourceConverter;
			if (liveData != null) return liveData;
			if (module.DataModules != null && module.DataModules.TryGetValue(typeof(Data_ResourceConverter), out ModuleData value) && value is Data_ResourceConverter converterData) return converterData;
			return null;
		}

		private static Data_SolarPanel? GetSolarPanelData(Module_SolarPanel? module)
		{
			if (module == null) return null;
			if (module.DataModules != null && module.DataModules.TryGetValue(typeof(Data_SolarPanel), out ModuleData value) && value is Data_SolarPanel solarData) return solarData;
			return SolarPanelBehaviourDataField?.GetValue(module) as Data_SolarPanel;
		}

		private static Data_SolarPanel? GetSolarPanelData(PartComponentModule_SolarPanel? module)
		{
			if (module == null) return null;
			if (module.DataModules != null && module.DataModules.TryGetByType<Data_SolarPanel>(out Data_SolarPanel value) && value != null) return value;
			return SolarPanelSimulationDataField?.GetValue(module) as Data_SolarPanel;
		}

		private static Data_Engine? GetEngineData(Module_Engine? module)
		{
			if (module == null) return null;
			if (module.DataEngine != null) return module.DataEngine;
			if (module.DataModules != null && module.DataModules.TryGetValue(typeof(Data_Engine), out ModuleData value) && value is Data_Engine engineData) return engineData;
			return null;
		}

		private static Data_Decouple? GetDecoupleData(Module_Decouple? module)
		{
			if (module == null) return null;
			if (module.DataModules != null && module.DataModules.TryGetValue(typeof(Data_Decouple), out ModuleData value) && value is Data_Decouple decoupleData) return decoupleData;
			return DecoupleDataField?.GetValue(module) as Data_Decouple;
		}

		internal static bool ApplyFlightEngineProperties(PartComponent? part, Data_JunkyardScale scaleData, bool enabled)
		{
			if (scaleData.EngineThrustBaselineVersion < 1) return true;
			if (part == null) return false;
			if (!part.TryGetModule<PartComponentModule_Engine>(out PartComponentModule_Engine engineModule) || engineModule == null)
			{
				UnityEngine.Debug.LogWarning("[Junkyard Scaling] Flight engine component is not ready on " + part.PartName);
				return false;
			}
			if (!engineModule.DataModules.TryGetByType<Data_Engine>(out Data_Engine engineData) || engineData == null)
			{
				UnityEngine.Debug.LogWarning("[Junkyard Scaling] Flight engine data is not ready on " + part.PartName);
				return false;
			}
			EngineSimulationDataField?.SetValue(engineModule, engineData);
			return ApplyFlightEngineDataScale(engineData, scaleData, enabled, part.PartName, engineModule.ModuleEntity);
		}

		internal static bool ApplyFlightSolarPanelProperties(PartComponent? part, Data_JunkyardScale scaleData, bool enabled)
		{
			if (part == null || scaleData == null || !ScaleRules.IsValid(scaleData.Scale)) return false;
			if (!part.TryGetModule<PartComponentModule_SolarPanel>(out PartComponentModule_SolarPanel solarPanelModule) || solarPanelModule == null) return true;
			Data_SolarPanel? solarPanelData = GetSolarPanelData(solarPanelModule);
			if (solarPanelData == null)
			{
				UnityEngine.Debug.LogWarning("[Junkyard Scaling] Flight solar panel data is not ready on " + part.PartName);
				return false;
			}
			if (scaleData.SolarPanelEfficiencyBaselineVersion < 1)
			{
				scaleData.SolarPanelEfficiencyBaseline = solarPanelData.EfficiencyMultiplier;
				scaleData.SolarPanelEfficiencyBaselineVersion = 1;
			FlightScalePersistence.Remember(part.GlobalId.Guid, scaleData, part.PartName);
			}
			double areaMultiplier = enabled ? new ScaleRules(scaleData.Scale).Area : 1.0;
			solarPanelData.EfficiencyMultiplier = scaleData.SolarPanelEfficiencyBaseline * (float)areaMultiplier;
			SolarPanelSimulationDataField?.SetValue(solarPanelModule, solarPanelData);
			try
			{
				EntityManager manager = scaleData.GetBoundManager();
				if (manager.Exists(solarPanelModule.ModuleEntity))
				{
					BindAndNotifyScaledModuleData(manager, solarPanelData, solarPanelModule.ModuleEntity, part.PartName + " (solar panel)");
				}
			}
			catch (Exception exception)
			{
				UnityEngine.Debug.LogWarning("[Junkyard Scaling] Flight solar panel config sync failed on " + part.PartName + ": " + exception.GetBaseException().Message);
			}
			ScalingLog.Debug("[Junkyard Scaling] Applied solar panel generation part=" + part.PartName + " scale=" + scaleData.Scale + " propertyScaling=" + enabled + " efficiency=" + solarPanelData.EfficiencyMultiplier);
			return true;
		}

		internal static bool ApplyFlightModuleFieldProperties(PartComponent? part, Data_JunkyardScale scaleData, bool enabled)
		{
			if (part == null || scaleData == null || !ScaleRules.IsValid(scaleData.Scale)) return false;
			return ModuleFieldScaling.ApplyToPartComponent(part, scaleData, enabled);
		}

		internal static bool ApplyFlightViewEngineProperties(Module_Engine viewEngine, PartComponent part, Data_JunkyardScale scaleData, bool enabled)
		{
			if (scaleData.EngineThrustBaselineVersion < 1) return true;
			Data_Engine? engineData = null;
			Entity fallbackEntity = default;
			if (part.TryGetModule<PartComponentModule_Engine>(out PartComponentModule_Engine componentEngine) && componentEngine != null && componentEngine.DataModules.TryGetByType<Data_Engine>(out Data_Engine componentData) && componentData != null)
			{
				engineData = componentData;
				fallbackEntity = componentEngine.ModuleEntity;
				EngineSimulationDataField?.SetValue(componentEngine, componentData);
			}
			else
			{
				engineData = GetEngineData(viewEngine);
				fallbackEntity = viewEngine.ModuleEntity;
			}
			if (engineData == null) return false;
			viewEngine.DataEngine = engineData;
			if (viewEngine.DataModules != null) viewEngine.DataModules[typeof(Data_Engine)] = engineData;
			return ApplyFlightEngineDataScale(engineData, scaleData, enabled, part.PartName + " (view/plume)", fallbackEntity);
		}

		private static bool ApplyFlightEngineDataScale(Data_Engine engineData, Data_JunkyardScale scaleData, bool enabled, string partName, Entity fallbackEntity)
		{
			float thrustMultiplier = enabled ? (float)new ScaleRules(scaleData.Scale).Volume : 1f;
			engineData.MinFuelFlow = scaleData.EngineMinFuelFlowBaseline * thrustMultiplier;
			engineData.MaxFuelFlow = scaleData.EngineMaxFuelFlowBaseline * thrustMultiplier;
			if (engineData.engineModes != null)
			{
				Data_Engine.EngineMode[] scaledModes = new Data_Engine.EngineMode[engineData.engineModes.Length];
				for (int i = 0; i < engineData.engineModes.Length; i++)
				{
					Data_Engine.EngineMode? sourceMode = engineData.engineModes[i];
					if (sourceMode == null) continue;
					Data_Engine.EngineMode scaledMode = (Data_Engine.EngineMode)EngineModeCloneMethod.Invoke(sourceMode, null)!;
					int baselineIndex = FindEngineBaselineIndex(scaleData, sourceMode, i);
					if (baselineIndex >= 0)
					{
						scaledMode.minThrust = scaleData.EngineMinThrustBaseline[baselineIndex] * thrustMultiplier;
						scaledMode.maxThrust = scaleData.EngineMaxThrustBaseline[baselineIndex] * thrustMultiplier;
					}
					scaledModes[i] = scaledMode;
				}
				engineData.engineModes = scaledModes;
			}

			bool isBound = false;
			try
			{
				bool worldCreated = ModuleDataIsEntityWorldCreatedProperty?.GetValue(engineData) is bool isCreated && isCreated;
				if (!worldCreated) return false;
				object? boundManager = ModuleDataBoundEntityManagerProperty?.GetValue(engineData);
				if (!(boundManager is EntityManager manager)) return false;
				Entity entity = engineData.Entity;
				if (entity == Entity.Null) entity = fallbackEntity;
				isBound = manager.Exists(entity);
				if (isBound) BindAndNotifyScaledModuleData(manager, engineData, entity, partName);
			}
			catch (Exception exception)
			{
				UnityEngine.Debug.LogWarning("[Junkyard Scaling] Flight engine config bind failed on " + partName + ": " + exception.GetBaseException().Message);
			}
			string thrust = engineData.engineModes != null && engineData.engineModes.Length > 0 && engineData.engineModes[0] != null
				? " min/max=" + engineData.engineModes[0].minThrust + "/" + engineData.engineModes[0].maxThrust
				: " no-engine-modes";
			ScalingLog.Debug("[Junkyard Scaling] Applied flight engine thrust part=" + partName + thrust + " fuel-flow=" + engineData.MinFuelFlow + "/" + engineData.MaxFuelFlow + " bound=" + isBound);
			return isBound;
		}

		private static int FindEngineBaselineIndex(Data_JunkyardScale scaleData, Data_Engine.EngineMode mode, int index)
		{
			if (scaleData.EngineMinThrustBaseline == null || scaleData.EngineMaxThrustBaseline == null) return -1;
			string id = mode.engineID ?? string.Empty;
			if (!string.IsNullOrEmpty(id) && scaleData.EngineThrustModeIds != null)
			{
				for (int i = 0; i < scaleData.EngineThrustModeIds.Length; i++)
				{
					if (string.Equals(scaleData.EngineThrustModeIds[i], id, StringComparison.Ordinal)) return i;
				}
			}
			return index < scaleData.EngineMinThrustBaseline.Length && index < scaleData.EngineMaxThrustBaseline.Length ? index : -1;
		}

		internal static void ApplyFlightStructuralProperties(PartComponent? part, Data_JunkyardScale scaleData, bool enabled)
		{
			if (part == null || scaleData.StructuralBaselineVersion < 1) return;
			float linearMultiplier = enabled ? scaleData.Scale : 1f;
			bool isWheel = ModuleFieldScaling.HasWheelModule(scaleData) || ModuleFieldScaling.HasWheelModule(part.PartData?.serializedPartModules);
			double forceExponent = isWheel ? 3.0 : 2.0;
			double forceTolerance = isWheel ? ScaleRules.WheelStressToleranceMultiplier : ScaleRules.JointStressToleranceMultiplier;
			double forceMultiplier = enabled ? forceTolerance * Math.Pow(scaleData.Scale, forceExponent) : 1.0;
			double torqueTolerance = isWheel ? ScaleRules.WheelStressToleranceMultiplier : ScaleRules.JointStressToleranceMultiplier;
			double torqueMultiplier = enabled ? torqueTolerance * Math.Pow(scaleData.Scale, 3.0) : 1.0;
			part.CrashTolerance = scaleData.CrashToleranceBaseline * linearMultiplier;
			part.BreakingForce = scaleData.BreakingForceBaseline * forceMultiplier;
			part.BreakingTorque = scaleData.BreakingTorqueBaseline * torqueMultiplier;
			ScalingLog.Debug("[Junkyard Scaling] Applied flight structural properties part=" + part.PartName + " crashTolerance=" + part.CrashTolerance + " breakingForce=" + part.BreakingForce + " breakingTorque=" + part.BreakingTorque);
		}

		private void SynchronizeScaledPartModuleData(ObjectAssemblyPart? target, PartData? partData, double scale, bool scalePartProperties)
		{
			double volumeMultiplier = scalePartProperties ? new ScaleRules(scale).Volume : 1.0;
			double thrustMultiplier = volumeMultiplier;
			string partName = target?.PartName ?? gameObject.name;
			ModuleFieldScaling.ApplyToSerializedModules(partData?.serializedPartModules, ScaleData, scale, scalePartProperties);
			ModuleFieldScaling.ApplyToSerializedModules(target?.RawPartModules, ScaleData, scale, scalePartProperties);

			// Keep the live converter module in sync as well as serialized part data.
			// Redux caches its ingredient/product rates, so refresh that cache before launch.
			Module_ResourceConverter? resourceConverterModule = GetResourceConverterModule(target);
			Data_ResourceConverter? resourceConverterData = GetResourceConverterData(resourceConverterModule);
			if (resourceConverterModule != null && resourceConverterData != null)
			{
				ModuleFieldScaling.ApplyToRuntimeDataObject(resourceConverterData, ScaleData, (float)scale, scalePartProperties, target?.GlobalId.Guid ?? Guid.Empty, partName);
				if (resourceConverterModule.DataModules != null) resourceConverterModule.DataModules[typeof(Data_ResourceConverter)] = resourceConverterData;
				ResourceConverterBehaviourDataField?.SetValue(resourceConverterModule, resourceConverterData);
				ModuleFieldScaling.ApplyToSerializedModules(partData?.serializedPartModules, ScaleData, scale, scalePartProperties);
				ModuleFieldScaling.ApplyToSerializedModules(target?.RawPartModules, ScaleData, scale, scalePartProperties);
				ReplaceRawModuleData(target, resourceConverterModule.PartComponentModuleType, typeof(Module_ResourceConverter), resourceConverterData);
				ModuleFieldScaling.RefreshResourceConverterRuntime(resourceConverterData, resourceConverterModule.ComponentModule, partName);
				int rateBaselineCount = ScaleData.ModuleFieldBaselines.Count(b => b.DataType == typeof(Data_ResourceConverter).FullName && b.FieldName.StartsWith("$ResourceConverterRate$", StringComparison.Ordinal));
				ScalingLog.Debug("[Junkyard Scaling] Applied resource converter rates part=" + partName + " scale=" + scale + " propertyScaling=" + scalePartProperties + " rateBaselines=" + rateBaselineCount);
			}

			Module_Engine? engineModule = GetEngineModule(target);
			Data_Engine? sourceEngine = GetEngineData(engineModule);
			if (engineModule != null && sourceEngine != null && ScaleData.EngineThrustBaselineVersion >= 1)
			{
				// Preserve the bound Data_Engine object so Redux's active part module
				// observes the replacement engine-mode array immediately.
				Data_Engine scaledEngine = sourceEngine;
				if (ScaleData.EngineFuelFlowBaselineVersion >= 1)
				{
					scaledEngine.MinFuelFlow = ScaleData.EngineMinFuelFlowBaseline * (float)thrustMultiplier;
					scaledEngine.MaxFuelFlow = ScaleData.EngineMaxFuelFlowBaseline * (float)thrustMultiplier;
				}
				if (sourceEngine.engineModes != null)
				{
					Data_Engine.EngineMode[] scaledModes = new Data_Engine.EngineMode[sourceEngine.engineModes.Length];
					for (int i = 0; i < sourceEngine.engineModes.Length; i++)
					{
						Data_Engine.EngineMode? sourceMode = sourceEngine.engineModes[i];
						if (sourceMode == null) continue;
						Data_Engine.EngineMode scaledMode = (Data_Engine.EngineMode)EngineModeCloneMethod.Invoke(sourceMode, null)!;
						int baselineIndex = FindEngineBaselineIndex(sourceMode, i);
						if (baselineIndex >= 0)
						{
							scaledMode.minThrust = ScaleData.EngineMinThrustBaseline[baselineIndex] * (float)thrustMultiplier;
							scaledMode.maxThrust = ScaleData.EngineMaxThrustBaseline[baselineIndex] * (float)thrustMultiplier;
						}
						scaledModes[i] = scaledMode;
					}
					scaledEngine.engineModes = scaledModes;
				}
				engineModule.DataModules[typeof(Data_Engine)] = scaledEngine;
				engineModule.DataEngine = scaledEngine;
				if (engineModule.ComponentModule is PartComponentModule_Engine simulationEngineModule)
				{
					EngineSimulationDataField?.SetValue(simulationEngineModule, scaledEngine);
				}
				ReplaceRawModuleData(target, engineModule.PartComponentModuleType, typeof(Module_Engine), scaledEngine);
				EntityManager engineManager = ScaleData.GetBoundManager();
				bool configRebound = false;
				try
				{
					configRebound = engineManager.Exists(engineModule.ModuleEntity);
					if (configRebound)
					{
						// Redux snapshots engineModes into EngineConfigBlob when Data_Engine binds.
						// Mutating the live fields alone leaves the engine's simulation config stale.
						BindAndNotifyScaledModuleData(engineManager, scaledEngine, engineModule.ModuleEntity, partName);
					}
				}
				catch (Exception exception)
				{
					UnityEngine.Debug.LogWarning("[Junkyard Scaling] Engine config is not bound yet on " + partName + ": " + exception.GetBaseException().Message);
				}
				string thrust = scaledEngine.engineModes != null && scaledEngine.engineModes.Length > 0 && scaledEngine.engineModes[0] != null
					? " min/max=" + scaledEngine.engineModes[0].minThrust + "/" + scaledEngine.engineModes[0].maxThrust
					: " no-engine-modes";
				ScalingLog.Debug("[Junkyard Scaling] Applied live engine thrust part=" + partName + thrust + " fuel-flow=" + scaledEngine.MinFuelFlow + "/" + scaledEngine.MaxFuelFlow + " bound-data=preserved config-rebound=" + configRebound + " backing=" + engineModule.PartBackingMode);
			}

			Module_Decouple? decoupleModule = GetDecoupleModule(target);
			Data_Decouple? sourceDecouple = GetDecoupleData(decoupleModule);
			if (decoupleModule != null && sourceDecouple != null && ScaleData.DecouplerImpulseBaselineVersion >= 1)
			{
				Data_Decouple scaledDecouple = new Data_Decouple();
				scaledDecouple.Copy(sourceDecouple);
				scaledDecouple.IsStageable = sourceDecouple.IsStageable;
				scaledDecouple.isOmniDecoupler = sourceDecouple.isOmniDecoupler;
				scaledDecouple.automaticDir = sourceDecouple.automaticDir;
				scaledDecouple.explosiveNodeID = sourceDecouple.explosiveNodeID;
				scaledDecouple.anchorName = sourceDecouple.anchorName;
				scaledDecouple.ejectionForce = ScaleData.DecouplerEjectionForceBaseline * (float)volumeMultiplier;
				float liveImpulse = ScaleData.DecouplerImpulseBaseline * (float)volumeMultiplier;
				scaledDecouple.EjectionImpulse.SetValue(liveImpulse);
				decoupleModule.DataModules[typeof(Data_Decouple)] = scaledDecouple;
				DecoupleDataField?.SetValue(decoupleModule, scaledDecouple);
				EntityManager manager = ScaleData.GetBoundManager();
				if (manager.Exists(decoupleModule.ModuleEntity) && manager.HasComponent<Redux.Ecs.Modules.DecoupleData>(decoupleModule.ModuleEntity))
				{
					Redux.Ecs.Modules.DecoupleData ecsData = manager.GetComponentData<Redux.Ecs.Modules.DecoupleData>(decoupleModule.ModuleEntity);
					ecsData.EjectionImpulse = liveImpulse;
					manager.SetComponentData(decoupleModule.ModuleEntity, ecsData);
				}
				else
				{
					UnityEngine.Debug.LogWarning("[Junkyard Scaling] Decoupler ECS impulse component is missing on " + partName + " backing=" + decoupleModule.PartBackingMode);
				}
				ReplaceRawModuleData(target, decoupleModule.PartComponentModuleType, typeof(Module_Decouple), scaledDecouple);
				ScalingLog.Debug("[Junkyard Scaling] Applied live decoupler impulse part=" + partName + " ejectionForce=" + scaledDecouple.ejectionForce + " impulse=" + liveImpulse + " backing=" + decoupleModule.PartBackingMode);
			}

			Module_SolarPanel? solarPanelModule = GetSolarPanelModule(target);
			Data_SolarPanel? solarPanelData = GetSolarPanelData(solarPanelModule);
			if (solarPanelModule != null && solarPanelData != null && ScaleData.SolarPanelEfficiencyBaselineVersion >= 1)
			{
				double solarAreaMultiplier = scalePartProperties ? new ScaleRules(scale).Area : 1.0;
				solarPanelData.EfficiencyMultiplier = ScaleData.SolarPanelEfficiencyBaseline * (float)solarAreaMultiplier;
				solarPanelModule.DataModules[typeof(Data_SolarPanel)] = solarPanelData;
				SolarPanelBehaviourDataField?.SetValue(solarPanelModule, solarPanelData);
				try
				{
					EntityManager manager = ScaleData.GetBoundManager();
					if (manager.Exists(solarPanelModule.ModuleEntity))
					{
						BindAndNotifyScaledModuleData(manager, solarPanelData, solarPanelModule.ModuleEntity, partName + " (solar panel)");
					}
				}
				catch (Exception exception)
				{
					UnityEngine.Debug.LogWarning("[Junkyard Scaling] Solar panel config sync failed on " + partName + ": " + exception.GetBaseException().Message);
				}
				ReplaceRawModuleData(target, solarPanelModule.PartComponentModuleType, typeof(Module_SolarPanel), solarPanelData);
				ScalingLog.Debug("[Junkyard Scaling] Applied solar panel generation part=" + partName + " scale=" + scale + " propertyScaling=" + scalePartProperties + " efficiency=" + solarPanelData.EfficiencyMultiplier);
			}

			if (partData?.serializedPartModules != null && target?.RawPartModules != null)
			{
				foreach (SerializedPartModule serialized in partData.serializedPartModules)
				{
					if (serialized.BehaviourType == typeof(Module_Engine) || serialized.BehaviourType == typeof(Module_Decouple) || serialized.BehaviourType == typeof(Module_SolarPanel) || serialized.BehaviourType == typeof(Module_ResourceConverter))
					{
						ReplaceRawSerializedPartModule(target.RawPartModules, serialized);
					}
				}
			}
		}

		private int FindEngineBaselineIndex(Data_Engine.EngineMode mode, int index)
		{
			if (ScaleData.EngineMinThrustBaseline == null || ScaleData.EngineMaxThrustBaseline == null)
			{
				return -1;
			}
			string id = mode.engineID ?? string.Empty;
			if (!string.IsNullOrEmpty(id) && ScaleData.EngineThrustModeIds != null)
			{
				for (int i = 0; i < ScaleData.EngineThrustModeIds.Length; i++)
				{
					if (string.Equals(ScaleData.EngineThrustModeIds[i], id, StringComparison.Ordinal)) return i;
				}
			}
			return index < ScaleData.EngineMinThrustBaseline.Length && index < ScaleData.EngineMaxThrustBaseline.Length ? index : -1;
		}

		private static void ReplaceRawModuleData(ObjectAssemblyPart? target, Type componentType, Type behaviourType, ModuleData data)
		{
			List<SerializedPartModule>? rawModules = target?.RawPartModules;
			if (rawModules == null) return;
			for (int i = 0; i < rawModules.Count; i++)
			{
				SerializedPartModule raw = rawModules[i];
				if (raw.ComponentType != componentType && raw.BehaviourType != behaviourType) continue;
				List<SerializedModuleData> moduleData = raw.ModuleData != null ? new List<SerializedModuleData>(raw.ModuleData) : new List<SerializedModuleData>();
				int dataIndex = moduleData.FindIndex(item => item.DataObject != null && item.DataObject.GetType() == data.GetType());
				SerializedModuleData serializedData = SerializedModuleData.Snapshot(data);
				if (dataIndex >= 0) moduleData[dataIndex] = serializedData;
				else moduleData.Add(serializedData);
				raw.ModuleData = moduleData;
				rawModules[i] = raw;
				return;
			}
		}

		private static void ReplaceRawSerializedPartModule(List<SerializedPartModule> rawModules, SerializedPartModule scaled)
		{
			for (int i = 0; i < rawModules.Count; i++)
			{
				if (rawModules[i].ComponentType == scaled.ComponentType || rawModules[i].BehaviourType == scaled.BehaviourType)
				{
					rawModules[i] = scaled;
					return;
				}
			}
		}

		internal static void BindAndNotifyScaledModuleData(EntityManager manager, ModuleData data, Entity moduleEntity, string partName, Action? afterBind = null)
		{
			try
			{
				if (!manager.Exists(moduleEntity)) return;
				data.BindToEntity(manager, moduleEntity);
				afterBind?.Invoke();
				MethodInfo? notify = data.GetType().GetMethod("NotifyChanged", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
				ParameterInfo[]? parameters = notify?.GetParameters();
				if (notify == null || parameters == null || parameters.Length != 3) return;
				Type changesetType = parameters[2].ParameterType;
				object changeset = Activator.CreateInstance(changesetType)!;
				FieldInfo? valueField = changesetType.GetField("_value", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
				if (valueField != null)
				{
					valueField.SetValue(changeset, Convert.ChangeType(byte.MaxValue, valueField.FieldType));
				}
				notify.Invoke(data, new[] { (object)manager, moduleEntity, changeset });
			}
			catch (Exception exception)
			{
				UnityEngine.Debug.LogWarning("[Junkyard Scaling] Could not sync live module data for " + partName + ": " + exception.GetBaseException().Message);
			}
		}

		internal void SynchronizeSerializedData(ObjectAssemblyPart? target)
		{
			if (target?.RawPartModules == null)
			{
				return;
			}
			List<SerializedPartModule> rawPartModules = target.RawPartModules;
			for (int i = 0; i < rawPartModules.Count; i++)
			{
				SerializedPartModule value = rawPartModules[i];
				if (!(value.BehaviourType != typeof(Module_JunkyardScale)))
				{
					value.ModuleData = new List<SerializedModuleData>
					{
						SerializedModuleData.Snapshot(ScaleData)
					};
					rawPartModules[i] = value;
					break;
				}
			}
		}

		protected override void OnStart()
		{
			base.OnStart();
			if (visualApplied)
			{
				return;
			}
			float scale = ScaleData.Scale;
			if (float.IsNaN(scale) || float.IsInfinity(scale) || !ScaleRules.IsValid(scale))
			{
				return;
			}
			ScaleData.UpgradeVisualScale();
			if (!NeedsGeometryRestore(ScaleData))
			{
				visualApplied = true;
				return;
			}
			if (OABPart is ObjectAssemblyPart { Nodes: not null } objectAssemblyPart)
			{
				if (physicalBaseline == null)
				{
					PartData partData = gameObject.GetComponent<CorePartData>()?.Core?.data;
					physicalBaseline = ((partData != null) ? new TankPhysicalSnapshot(partData) : null);
				}
				if (physicalBaseline != null)
				{
					physicalBaseline.CaptureNodeBaselines(ScaleData);
				}
				ScaleData.CaptureNodeBaselines(objectAssemblyPart, scale);
				if (Math.Abs(scale - 1f) > 0.001f)
				{
					SetScale(scale, objectAssemblyPart, updateVisualScale: false);
				}
				OabGeometryAdapter.Capture(objectAssemblyPart, gameObject.transform, scale, ScaleData.Nodes).Apply(scale);
				ScalingLog.Debug("[Junkyard Scaling] OAB restore " + objectAssemblyPart.PartName + " requestedScale=" + ScaleData.Scale + " visualScale=" + ScaleData.GetVisualScale() + " effectiveScale=" + ScaleHierarchy.GetEffectiveScale(objectAssemblyPart) + " nodes=" + objectAssemblyPart.Nodes.Count);
			}
			else
			{
				if (Math.Abs(scale - 1f) > 0.001f)
				{
					SetScale(scale);
				}
				new GeometryScale(gameObject.transform).Apply(scale);
			}
			visualApplied = true;
		}

		protected override void AddDataModules()
		{
			base.AddDataModules();
			if (!DataModules.TryGetValue(typeof(Data_JunkyardScale), out var _))
			{
				DataModules.Add(typeof(Data_JunkyardScale), new Data_JunkyardScale
				{
					VisualScale = 1f,
					VisualScaleVersion = 1
				});
			}
		}
	}
	public class PartComponentModule_JunkyardScale : PartComponentModule
	{
		public override Type PartBehaviourModuleType => typeof(Module_JunkyardScale);

		public override void OnStart(double universalTime)
		{
			base.OnStart(universalTime);
			try
			{
				RestoreFlightState();
			}
			catch (Exception ex)
			{
				UnityEngine.Debug.LogWarning("[Junkyard Scaling] Flight restore failed: " + ex.Message);
			}
		}

		private void RestoreFlightState()
		{
			if (!(DataModules[typeof(Data_JunkyardScale)] is Data_JunkyardScale data_JunkyardScale) || float.IsNaN(data_JunkyardScale.Scale) || float.IsInfinity(data_JunkyardScale.Scale) || !ScaleRules.IsValid(data_JunkyardScale.Scale))
			{
				return;
			}
			if (Math.Abs(data_JunkyardScale.Scale - 1f) <= 0.001f)
			{
				return;
			}
			FlightScaleBridge.InvalidateJointStructuralInfo(Part);
			if (Part != null)
			{
				double sizeMeters = data_JunkyardScale.BaseDimensionVersion >= 1 && data_JunkyardScale.BaseDimensionMeters > 0f
					? data_JunkyardScale.BaseDimensionMeters * data_JunkyardScale.Scale
					: 0.0;
				ScalingCameraZoom.UpdatePartScale(Part.GlobalId.Guid, data_JunkyardScale.Scale, sizeMeters);
			}
		bool scalePartProperties = data_JunkyardScale.GetScalePartProperties();
			Module_JunkyardScale.ApplyFlightStructuralProperties(Part, data_JunkyardScale, scalePartProperties);
		Module_JunkyardScale.ApplyFlightEngineProperties(Part, data_JunkyardScale, scalePartProperties);
		Module_JunkyardScale.ApplyFlightSolarPanelProperties(Part, data_JunkyardScale, scalePartProperties);
			Module_JunkyardScale.ApplyFlightModuleFieldProperties(Part, data_JunkyardScale, scalePartProperties);
			double volume = scalePartProperties ? new ScaleRules(data_JunkyardScale.Scale).Volume : 1.0;
			ScalingLog.Debug("[Junkyard Scaling] Flight restore scale=" + data_JunkyardScale.Scale + " resources=" + (data_JunkyardScale.Resources?.Count ?? 0) + " properties=" + scalePartProperties + " originalDryMass=" + data_JunkyardScale.OriginalDryMass + " massDelta=" + (scalePartProperties ? data_JunkyardScale.OriginalDryMass * (volume - 1.0) : 0.0));
			ResourceContainer resourceContainer = Part?.PartResourceContainer;
			ResourceDefinitionDatabase resourceDefinitionDatabase = Game?.ResourceDefinitionDatabase ?? GameManager.Instance?.Game?.ResourceDefinitionDatabase;
			if (resourceContainer != null && resourceDefinitionDatabase != null && data_JunkyardScale.Resources != null)
			{
				foreach (Data_JunkyardScale.ResourceBaseline resource in data_JunkyardScale.Resources)
				{
					ResourceDefinitionID resourceIDFromName = resourceDefinitionDatabase.GetResourceIDFromName(resource.Name);
					if (resourceDefinitionDatabase.IsValidResourceID(resourceIDFromName) && !(resource.Capacity < 0.0))
					{
						double num = resource.Capacity * volume;
						double resourceCapacityUnits = resourceContainer.GetResourceCapacityUnits(resourceIDFromName);
						double resourceStoredUnits = resourceContainer.GetResourceStoredUnits(resourceIDFromName);
						double num2 = ((resourceCapacityUnits > 0.0) ? Math.Max(0.0, Math.Min(1.0, resourceStoredUnits / resourceCapacityUnits)) : 1.0);
						resourceContainer.SetResourceCapacity(resourceIDFromName, num);
						resourceContainer.SetResourceStoredUnits(resourceIDFromName, num * num2);
					}
				}
			}
			try
			{
				EntityManager boundManager = data_JunkyardScale.GetBoundManager();
				Entity entity = data_JunkyardScale.Entity;
				if (boundManager.Exists(entity))
				{
					MassModifierData componentData = new MassModifierData
					{
						Value = scalePartProperties ? (float)(data_JunkyardScale.OriginalDryMass * (volume - 1.0)) : 0f
					};
					if (boundManager.HasComponent<MassModifierData>(entity))
					{
						boundManager.SetComponentData(entity, componentData);
					}
					else
					{
						boundManager.AddComponentData(entity, componentData);
					}
					ScalingLog.Debug("[Junkyard Scaling] Applied flight mass modifier value=" + componentData.Value + " part=" + (Part?.PartName ?? "<unknown>"));
				}
			}
			catch (Exception ex)
			{
				UnityEngine.Debug.LogWarning("[Junkyard Scaling] Flight mass restore failed: " + ex.Message);
			}
		}
	}
	public sealed class OabGeometryAdapter
	{
		private readonly ObjectAssemblyPart part;

		private readonly GeometryScale geometry;

		private readonly Transform partRoot;

		private readonly List<(IObjectAssemblyPartNode Node, Vector3 Position)> nodes;

		public OabGeometryAdapter(ObjectAssemblyPart part, Transform visualRoot, Transform partRoot, IEnumerable<(IObjectAssemblyPartNode Node, Vector3 Position)> originalNodes)
		{
			this.part = part ?? throw new ArgumentNullException("part");
			this.partRoot = partRoot;
			geometry = new GeometryScale(visualRoot);
			geometry.Bind(part);
			nodes = new List<(IObjectAssemblyPartNode, Vector3)>(originalNodes);
		}

		public static OabGeometryAdapter Capture(ObjectAssemblyPart part, Transform visualRoot, double currentScale = 1.0, IReadOnlyList<Data_JunkyardScale.NodeBaseline>? savedNodes = null, Transform? nodeRoot = null)
		{
			if (part == null)
			{
				throw new ArgumentNullException("part");
			}
			if ((object)nodeRoot == null)
			{
				nodeRoot = part.PartTransform;
			}
			List<(IObjectAssemblyPartNode, Vector3)> list = new List<(IObjectAssemblyPartNode, Vector3)>();
			foreach (IObjectAssemblyPartNode node in part.Nodes)
			{
				Vector3 item = nodeRoot.InverseTransformPoint(node.NodeTransform.position);
				if (savedNodes != null)
				{
					foreach (Data_JunkyardScale.NodeBaseline savedNode in savedNodes)
					{
						if (string.Equals(savedNode.Tag, node.NodeTag, StringComparison.Ordinal))
						{
							item = savedNode.Position;
							break;
						}
					}
				}
				list.Add((node, item));
			}
			return new OabGeometryAdapter(part, visualRoot, nodeRoot, list);
		}

		public void Apply(double scale)
		{
			if (part.PartTransform == null)
			{
				return;
			}
			new ScaleRules(scale);
			geometry.Apply(scale);
			foreach (var node in nodes)
			{
				IObjectAssemblyPartNode item = node.Node;
				Vector3 item2 = node.Position;
				if (item.NodeTransform != null)
				{
					// Nested children inherit this movement; Redux's setter handles other connected transforms.
					ScaleHierarchy.SetNodeLocalPosition(part, item, item2);
				}
			}
			ScaleHierarchy.ApplyDescendantLocalScales(part);
			if (part.TryGetModule<Module_Fairing>(out var fairing) && fairing != null)
			{
			}
		}

		public void Reset()
		{
			Apply(1.0);
		}
	}
	public sealed class ReduxPlugin : ISpaceWarpMod
	{
		private Harmony? harmony;

		private Sprite? icon;

		private Texture2D? iconTexture;

		private const string ButtonId = "JunkyardScaling.OAB";

		public SpaceWarp2.API.Logging.ILogger SWLogger { get; set; }

		public IConfigFile SWConfiguration { get; set; }

		public SpaceWarpPluginDescriptor SWMetadata { get; set; }

		public void OnPreInitialized()
		{
		}

		public void OnInitialized()
		{
			harmony = new Harmony("junkyard.scaling.prototype");
			harmony.PatchAll(typeof(ReduxPlugin).Assembly);
		}

		public void OnPostInitialized()
		{
		}

		public void OnCampaignLoaded()
		{
			// Flight part modules restore their saved scale before this callback. Resetting here
			// would erase the camera's scaled-part registry immediately after loading a save.
			// OnCampaignUnloading already clears stale camera state between campaigns.
			VabEnvironmentVisibility.ApplyCurrent();
			SceneManager.activeSceneChanged += OnActiveSceneChanged;
			ScalingPanelWindow.Create();
			icon = LoadAppbarIcon() ?? Sprite.Create(Texture2D.whiteTexture, new Rect(0f, 0f, 2f, 2f), new Vector2(0.5f, 0.5f));
			Appbar.RegisterOABAppButton("JunkyardScaling", "Junkyard Scaling", ButtonId, icon, (bool open) =>
			{
				ScalingPanelWindow.SetVisible(open);
				if (!open)
				{
					ScalePreview.Clear();
				}
			});
		}

		internal static void ToggleScalingPanelFromHotkey()
		{
			if (GameManager.Instance?.Game?.OAB?.Current == null) return;
			bool open = !ScalingPanelWindow.IsVisible;
			ScalingPanelWindow.SetVisible(open);
			if (!open) ScalePreview.Clear();
			ScalingLog.Debug("[Junkyard Scaling] Toggled scaling panel with J key open=" + open);
		}

		public void OnCampaignUnloading()
		{
			FlightScaleBridge.ClearTransientState();
			ScalingCameraZoom.Reset();
			VabEnvironmentVisibility.Restore();
			FlightScalePersistence.Flush();
			SceneManager.activeSceneChanged -= OnActiveSceneChanged;
			ScalePreview.Clear();
			ScalingPanelWindow.Dispose();
			Appbar.Unregister(ButtonId);
			if (icon != null)
			{
				UnityEngine.Object.Destroy(icon);
			}
			if (iconTexture != null)
			{
				UnityEngine.Object.Destroy(iconTexture);
			}
			icon = null;
			iconTexture = null;
		}

		private static void OnActiveSceneChanged(Scene oldScene, Scene newScene)
		{
			bool wasFlight = oldScene.name.IndexOf("Flight", StringComparison.OrdinalIgnoreCase) >= 0;
			bool isFlight = newScene.name.IndexOf("Flight", StringComparison.OrdinalIgnoreCase) >= 0;
			if (wasFlight && !isFlight)
			{
				ScalingCameraZoom.Reset();
				FlightScaleBridge.ClearTransientState();
			}
			if (isFlight) SavedAttachmentOffsetRestorePatch.ClearPending();
			if (!isFlight) return;
			CloseScalingPanelForLaunch();
			ScalingLog.Debug("[Junkyard Scaling] Closed the scaling panel on entering scene " + newScene.name + ".");
		}

		internal static void CloseScalingPanelForLaunch()
		{
			if (!ScalingPanelWindow.IsVisible) return;
			ScalingPanelWindow.SetVisible(false);
			ScalePreview.Clear();
			ScalingLog.Debug("[Junkyard Scaling] Closed scaling panel for craft launch.");
		}

		internal static void PrepareForOabLaunch()
		{
			CloseScalingPanelForLaunch();
			// OAB parts carry their own saved module data. Discard cached snapshots from a
			// previous vessel before Redux assigns IDs to this launch.
			FlightScaleBridge.ClearTransientState();
		}

		private Sprite? LoadAppbarIcon()
		{
			const string assetName = "JunkyardScaling.Assets.JunkyardScalingAppbar.png";
			using Stream? stream = typeof(ReduxPlugin).Assembly.GetManifestResourceStream(assetName);
			if (stream == null)
			{
				UnityEngine.Debug.LogWarning("[Junkyard Scaling] Appbar icon asset is missing.");
				return null;
			}

			using MemoryStream buffer = new MemoryStream();
			stream.CopyTo(buffer);
			iconTexture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
			if (!ImageConversion.LoadImage(iconTexture, buffer.ToArray(), true))
			{
				UnityEngine.Object.Destroy(iconTexture);
				iconTexture = null;
				UnityEngine.Debug.LogWarning("[Junkyard Scaling] Appbar icon could not be loaded.");
				return null;
			}

			iconTexture.filterMode = FilterMode.Bilinear;
			iconTexture.wrapMode = TextureWrapMode.Clamp;
			return Sprite.Create(iconTexture, new Rect(0f, 0f, iconTexture.width, iconTexture.height), new Vector2(0.5f, 0.5f), 100f);
		}
	}
	internal static class ScaleHierarchy
	{
		internal sealed class NodeWorldSnapshot
		{
			internal readonly Dictionary<IObjectAssemblyPartNode, Vector3> WorldPositions = new Dictionary<IObjectAssemblyPartNode, Vector3>();
			internal readonly Dictionary<IObjectAssemblyPartNode, Vector3> LocalPositions = new Dictionary<IObjectAssemblyPartNode, Vector3>();
		}

		internal static NodeWorldSnapshot CaptureNodeWorldPositions(ObjectAssemblyPart part)
		{
			NodeWorldSnapshot snapshot = new NodeWorldSnapshot();
			if (part?.Nodes == null) return snapshot;
			foreach (IObjectAssemblyPartNode node in part.Nodes)
			{
				if (node?.NodeTransform != null)
				{
					snapshot.WorldPositions[node] = node.NodeTransform.position;
					snapshot.LocalPositions[node] = node.NodeTransform.localPosition;
				}
			}
			return snapshot;
		}

		internal static bool SetNodeLocalPosition(ObjectAssemblyPart part, IObjectAssemblyPartNode node, Vector3 localPosition)
		{
			Transform partTransform = part.PartTransform;
			if (partTransform != null && node?.NodeTransform != null && !node.ConnectionIsParent &&
				node.ConnectedPart is ObjectAssemblyPart connectedPart && connectedPart.PartTransform != null &&
				connectedPart.PartTransform.IsChildOf(partTransform))
			{
				// The child already inherits this movement through Unity's transform hierarchy.
				// Redux's setter would translate it a second time while keeping the node aligned.
				node.NodeTransform.localPosition = localPosition;
				return true;
			}
			part.SetNodeLocalPosition(node, localPosition);
			return false;
		}

		private static void ApplyNodeBaselines(ObjectAssemblyPart part, NodeWorldSnapshot snapshot)
		{
			if (part?.PartTransform == null || part.Nodes == null ||
				!part.TryGetModule<Module_JunkyardScale>(out var module) || module == null) return;
			module.ScaleData.CaptureNodeBaselines(part);
			foreach (IObjectAssemblyPartNode node in part.Nodes)
			{
				if (node?.NodeTransform == null) continue;
				Vector3 localPosition = Vector3.zero;
				bool hasBaseline = false;
				foreach (Data_JunkyardScale.NodeBaseline baseline in module.ScaleData.Nodes)
				{
					if (string.Equals(baseline.Tag, node.NodeTag, StringComparison.Ordinal))
					{
						localPosition = baseline.Position;
						hasBaseline = true;
						break;
					}
				}
				if (!hasBaseline && !snapshot.LocalPositions.TryGetValue(node, out localPosition)) continue;
				// Rewind and reapply the scale-adjusted node position. The helper
				// keeps nested children with their hierarchy and uses Redux otherwise.
				bool hadSnapshot = snapshot.WorldPositions.TryGetValue(node, out Vector3 oldWorldPosition);
				if (hadSnapshot) node.NodeTransform.position = oldWorldPosition;
				else oldWorldPosition = node.NodeTransform.position;
				bool childFollowsHierarchy = SetNodeLocalPosition(part, node, localPosition);
				Vector3 nodeMotion = node.NodeTransform.position - oldWorldPosition;
				if (nodeMotion.sqrMagnitude > 0.0001f && node.ConnectedPart != null)
					ScalingLog.Debug("[Junkyard Scaling] " + (childFollowsHierarchy ? "Nested child node update" : "Native node update") +
						" part=" + part.PartName + " node=" + node.NodeTag + " connected=" + node.ConnectedPart.PartName +
						" parentFlag=" + node.ConnectionIsParent +
						" motion=" + nodeMotion);
			}
		}

		internal static void RefreshNodeBaselines(ObjectAssemblyPart part)
		{
			ApplyNodeBaselines(part, CaptureNodeWorldPositions(part));
		}

		internal static void ApplyParentHierarchy(ObjectAssemblyPart part)
		{
			if (part.ParentPart is ObjectAssemblyPart part2)
			{
				ApplyParentHierarchy(part2);
				ApplyLocalScale(part2);
			}
		}

		internal static void ApplyDescendantLocalScales(ObjectAssemblyPart part)
		{
			HashSet<ObjectAssemblyPart> visited = new HashSet<ObjectAssemblyPart> { part };
			ApplyDescendantLocalScales(part, visited);
			if (part.PartTransform == null || part.Assembly?.Parts == null) return;

			List<(ObjectAssemblyPart Part, int Depth)> descendants = new List<(ObjectAssemblyPart, int)>();
			foreach (IObjectAssemblyPart item in part.Assembly.Parts)
			{
				if (item is not ObjectAssemblyPart child || child.PartTransform == null || visited.Contains(child)) continue;
				int logicalDepth = GetLogicalDescendantDepth(child, part);
				int transformDepth = GetTransformDescendantDepth(child.PartTransform, part.PartTransform);
				int depth = Math.Max(logicalDepth, transformDepth);
				if (depth > 0) descendants.Add((child, depth));
			}
			descendants.Sort((left, right) => left.Depth.CompareTo(right.Depth));
			foreach ((ObjectAssemblyPart child, int _) in descendants)
			{
				if (!visited.Add(child)) continue;
				ApplyLocalScale(child);
				ApplyDescendantLocalScales(child, visited);
			}
		}

		private static int GetLogicalDescendantDepth(ObjectAssemblyPart candidate, ObjectAssemblyPart ancestor)
		{
			IObjectAssemblyPart? parent = candidate.ParentPart;
			for (int depth = 1; depth <= 128 && parent is ObjectAssemblyPart parentPart; depth++, parent = parentPart.ParentPart)
			{
				if (ReferenceEquals(parentPart, ancestor)) return depth;
			}
			return -1;
		}

		private static int GetTransformDescendantDepth(Transform candidate, Transform ancestor)
		{
			int depth = 0;
			for (Transform? current = candidate; current != null && current != ancestor; current = current.parent) depth++;
			return candidate.IsChildOf(ancestor) ? depth : -1;
		}

		private static void ApplyDescendantLocalScales(ObjectAssemblyPart part, HashSet<ObjectAssemblyPart> visited)
		{
			if (part.Nodes == null)
			{
				return;
			}
			foreach (IObjectAssemblyPartNode node in part.Nodes)
			{
				if (node?.ConnectedPart is not ObjectAssemblyPart child ||
					child.ParentPart is not ObjectAssemblyPart childParent ||
					!ReferenceEquals(childParent, part) || !visited.Add(child)) continue;
				ApplyLocalScale(child);
				ApplyDescendantLocalScales(child, visited);
			}
		}

		internal static void ApplyLocalScale(ObjectAssemblyPart part)
		{
			Transform partTransform = part.PartTransform;
			if (partTransform == null || !part.TryGetModule<Module_JunkyardScale>(out var module) || module == null)
			{
				return;
			}
			module.ScaleData.CaptureNodeBaselines(part);
			float detachedWorldScale = module.ScaleData.DetachedWorldScale;
			Vector3 desiredLocalScale;
			if (part.ParentPart == null && IsUsable(detachedWorldScale))
			{
				desiredLocalScale = GeometryScaleOwner.LocalScaleForWorld(partTransform, detachedWorldScale);
			}
			else if (part.ParentPart != null)
			{
				float inheritedScale = GetInheritedScale(part);
				float scale = module.ScaleData.Scale;
				if (!IsUsable(inheritedScale) || !IsUsable(scale))
				{
					return;
				}
				float num = scale / Mathf.Abs(inheritedScale);
				if (IsUsable(num))
				{
					if (Mathf.Abs(module.ScaleData.GetVisualScale() - num) > 0.0001f)
					{
						module.ScaleData.SetVisualScale(num);
						module.SynchronizeSerializedData(part);
					}
					desiredLocalScale = Vector3.one * num;
				}
				else return;
			}
			else
			{
				desiredLocalScale = Vector3.one * module.ScaleData.GetVisualScale();
			}
			if ((partTransform.localScale - desiredLocalScale).sqrMagnitude <= 1E-06f) return;
			NodeWorldSnapshot nodePositionsBeforeScale = CaptureNodeWorldPositions(part);
			partTransform.localScale = desiredLocalScale;
			ApplyNodeBaselines(part, nodePositionsBeforeScale);
		}

		internal static float GetEffectiveScale(ObjectAssemblyPart part)
		{
			if (part?.PartTransform == null)
			{
				return 1f;
			}
			if (part.ParentPart == null && part.TryGetModule<Module_JunkyardScale>(out var module) && module != null && IsUsable(module.ScaleData.DetachedWorldScale))
			{
				return module.ScaleData.DetachedWorldScale;
			}
			float localScale = GetLocalScale(part);
			return localScale * GetInheritedScale(part);
		}

		internal static float GetInheritedScale(ObjectAssemblyPart part)
		{
			Transform? partTransform = part.PartTransform;
			if (partTransform == null) return 1f;
			if (part.ParentPart is ObjectAssemblyPart parentPart &&
				parentPart.PartTransform != null && partTransform.IsChildOf(parentPart.PartTransform))
			{
				return GetEffectiveScale(parentPart);
			}
			// OAB's logical attachment graph does not always match Unity's Transform tree.
			// Only inherit the logical parent scale when its Transform contains this part.
			return ExternalParentScale(partTransform);
		}

		private static float GetLocalScale(ObjectAssemblyPart part)
		{
			if (part.TryGetModule<Module_JunkyardScale>(out var module) && module != null)
			{
				return module.ScaleData.GetVisualScale();
			}
			if (!(part.PartTransform != null))
			{
				return 1f;
			}
			return part.PartTransform.localScale.x;
		}

		private static float ExternalParentScale(Transform transform)
		{
			if (!(transform.parent != null))
			{
				return 1f;
			}
			return transform.parent.lossyScale.x;
		}

		private static bool IsUsable(float value) => ScaleRules.IsValid(value);
	}
	[HarmonyPatch(typeof(VABConsoleToolbox), "SetSelectedPart")]
	internal static class SelectionPatch
	{
		private static IObjectAssemblyPart? hoveredPart;
		private static ObjectAssemblyBuilder? builder;
		private static MethodInfo? getHoveredPartMethod;
		private static PropertyInfo? partUnderCursorProperty;
		private static bool loggedCursorReadFailure;

		private static void Postfix(IObjectAssemblyPart __0)
		{
			hoveredPart = __0;
		}

		internal static void SelectPartAtPointer(ObjectAssemblyPlacementTool? source = null)
		{
			if (!ScalingPanelWindow.IsVisible || ScalingPanelWindow.IsPointerOverWindow()) return;
			ObjectAssemblyPlacementTool? tool = source ?? FindPlacementTool();
			IObjectAssemblyPart? clickedPart = tool != null ? GetPartUnderCursor(tool) ?? hoveredPart : hoveredPart;
			if (clickedPart != null)
			{
				ScalePreview.Select(clickedPart);
				ScalingLog.Debug("[Junkyard Scaling] Right-click selected " + clickedPart.PartName + " for scaling.");
			}
		}

		internal static void UpdatePartUnderCursor()
		{
			if (!ScalingPanelWindow.IsVisible) return;
			ObjectAssemblyPlacementTool? tool = FindPlacementTool();
			if (tool != null) hoveredPart = GetPartUnderCursor(tool);
		}

		private static ObjectAssemblyPlacementTool? FindPlacementTool()
		{
			if (builder == null) builder = UnityEngine.Object.FindObjectOfType<ObjectAssemblyBuilder>();
			return builder != null ? builder.CurrentTool as ObjectAssemblyPlacementTool : null;
		}

		private static IObjectAssemblyPart? GetPartUnderCursor(ObjectAssemblyPlacementTool tool)
		{
			try
			{
				getHoveredPartMethod ??= AccessTools.Method(typeof(ObjectAssemblyPlacementTool), "GetHoveredPart");
				if (getHoveredPartMethod?.Invoke(tool, null) is IObjectAssemblyPart hovered) return hovered;
				partUnderCursorProperty ??= AccessTools.Property(typeof(ObjectAssemblyPlacementTool), "PartUnderCursor");
				return partUnderCursorProperty?.GetValue(tool) as IObjectAssemblyPart;
			}
			catch (Exception exception)
			{
				if (!loggedCursorReadFailure)
				{
					loggedCursorReadFailure = true;
					UnityEngine.Debug.LogWarning("[Junkyard Scaling] Could not read the OAB part under the cursor: " + exception.Message);
				}
				return null;
			}
		}
	}
	[HarmonyPatch(typeof(StagingDataProvider), nameof(StagingDataProvider.OpenPartInPartsManager))]
	internal static class BlockPartManagerOpenWhileScalingPatch
	{
		private static bool Prefix()
		{
			if (!ScalingPanelWindow.IsVisible) return true;
			ScalingLog.Debug("[Junkyard Scaling] Blocked Redux from opening the Parts Manager while the scaling panel is open.");
			return false;
		}
	}

	[HarmonyPatch(typeof(ViewDataProvider), nameof(ViewDataProvider.SetPartsManagerVisible))]
	internal static class BlockPartsManagerVisibilityWhileScalingPatch
	{
		private static bool Prefix(bool isVisible)
		{
			if (!isVisible || !ScalingPanelWindow.IsVisible) return true;
			ScalingLog.Debug("[Junkyard Scaling] Blocked Redux from showing the Parts Manager while the scaling panel is open.");
			return false;
		}
	}
	[HarmonyPatch(typeof(ObjectAssemblyToolbar), "AddRightClickListener")]
	internal static class GuardOabRightClickCallbacksWhileScalingPatch
	{
		private static bool loggedCallbackWrap;

		private static void Prefix(ref Action __1)
		{
			Action? original = __1;
			__1 = () =>
			{
				if (ScalingPanelWindow.IsVisible)
				{
					SelectionPatch.SelectPartAtPointer();
					ScalingLog.Debug("[Junkyard Scaling] Consumed OAB right-click while the scaling panel is open.");
					return;
				}
				original?.Invoke();
			};
			if (loggedCallbackWrap) return;
			loggedCallbackWrap = true;
			ScalingLog.Debug("[Junkyard Scaling] Wrapped Redux OAB right-click callbacks.");
		}
	}
	[HarmonyPatch(typeof(ObjectAssemblyPlacementTool), "SelectPartInPartsManager")]
	internal static class SelectRightClickedPartWhileBlockingPartsManagerPatch
	{
		private static bool Prefix(IObjectAssemblyPart partToSelect)
		{
			if (!ScalingPanelWindow.IsVisible) return true;
			if (partToSelect != null)
			{
				ScalePreview.Select(partToSelect);
				ScalingLog.Debug("[Junkyard Scaling] Selected right-clicked part " + partToSelect.PartName + " and blocked the Parts Manager.");
			}
			else
			{
				UnityEngine.Debug.LogWarning("[Junkyard Scaling] Redux tried to open the Parts Manager without providing a part target.");
			}
			return false;
		}
	}

	[HarmonyPatch(typeof(VABSizeLimits), nameof(VABSizeLimits.IsAssemblyOutOfBounds))]
	internal static class VabAssemblySizeLimitPatch
	{
		private static bool Prefix(ref bool __result)
		{
			if (!ScalingSettings.DisableVabAssemblySizeLimit)
			{
				return true;
			}

			__result = false;
			return false;
		}
	}

	[HarmonyPatch(typeof(ObjectAssemblyBuilder), "LaunchShip")]
	internal static class CloseScalingPanelWhenLaunchStartsPatch
	{
		private static void Prefix() => ReduxPlugin.PrepareForOabLaunch();
		private static void Postfix() => FlightScalePersistence.Flush();
	}
	[HarmonyPatch]
	internal static class CloseScalingPanelAtOabLaunchEventsPatch
	{
		private static IEnumerable<MethodBase> TargetMethods()
		{
			Type? eventManager = typeof(ObjectAssemblyBuilder).Assembly.GetType(
				"KSP.OAB.ObjectAssemblyBuilder+ObjectAssemblyBuilderEventsManager");
			if (eventManager == null)
			{
				UnityEngine.Debug.LogWarning("[Junkyard Scaling] Redux OAB launch event manager type was not found.");
				yield break;
			}
			foreach (string methodName in new[] { "BeginAssemblyLaunch", "SaveAndLaunch", "LaunchAtLocation" })
			{
				MethodInfo? method = AccessTools.Method(eventManager, methodName);
				if (method != null) yield return method;
			}
		}

		private static void Prefix() => ReduxPlugin.PrepareForOabLaunch();
		private static void Postfix() => FlightScalePersistence.Flush();
	}
	internal static class ReduxNotificationHelper
	{
		internal static void ShowPassive(string message)
		{
			try
			{
				NotificationManager? manager = GameManager.Instance?.Game?.Notifications;
				if (manager == null)
				{
					UnityEngine.Debug.LogWarning("[Junkyard Scaling] Redux notifications are not ready: " + message);
					return;
				}
				NotificationData notification = new NotificationData
				{
					Tier = NotificationTier.Passive,
					Primary = new NotificationLineItemData { LocKey = message },
					TimeStamp = GameManager.ElapsedRealTimeSinceStartup,
					Importance = NotificationImportance.Low,
					IsTimerActive = true,
					TimerDuration = 5f
				};
				manager.ProcessNotification(notification);
			}
			catch (Exception exception)
			{
				UnityEngine.Debug.LogWarning("[Junkyard Scaling] Could not show Redux notification: " + exception.GetBaseException().Message);
			}
		}
	}
	internal static class ScalePreview
	{
		private sealed class ScaleTarget
		{
			internal ObjectAssemblyPart Part = null!;

			internal Module_JunkyardScale Module = null!;

			internal OabGeometryAdapter Adapter = null!;

			internal float EffectiveScale;

			internal float BaseDimensionMeters;
		}

		private static OabGeometryAdapter? adapter;

		private static ObjectAssemblyPart? selectedPart;

		private static Module_JunkyardScale? selectedModule;

		private static float capturedScale = 1f;

		private static string? selectedName;

		private static string? message;

		private static float scale = 1f;

		private static float baseDimensionMeters;

		private static bool assemblyMode;

		private static readonly List<ScaleTarget> targets = new List<ScaleTarget>();

		private static readonly FieldInfo? BoundsDirtyField = typeof(ObjectAssemblyPart).GetField("isBoundsDirty", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);

		internal static event Action? StateChanged;

		internal static bool HasSelectedPart => adapter != null && selectedModule != null && targets.Count > 0;

		internal static bool AssemblyMode => assemblyMode;

		internal static int TargetPartCount => targets.Count;

		internal static string PartName => selectedName ?? "No part selected";

		internal static string? Message => message;

		internal static float CurrentScale => scale;

		internal static float CurrentSizeMeters => baseDimensionMeters > 0f ? baseDimensionMeters * scale : 0f;

		internal static float MinSizeMeters => baseDimensionMeters > 0f ? baseDimensionMeters * GetAllowedScaleRange().Min : ScalingSettings.MinSizeMeters;

		internal static float MaxSizeMeters => baseDimensionMeters > 0f ? baseDimensionMeters * GetAllowedScaleRange().Max : ScalingSettings.MaxSizeMeters;

		internal static int ResourceCount => selectedModule?.ScaleData.Resources?.Count ?? 0;

		public static void Clear()
		{
			if (adapter != null && selectedModule == null)
			{
				try
				{
					adapter.Reset();
				}
				catch (Exception ex)
				{
					UnityEngine.Debug.LogWarning("[Junkyard Scaling] Reset failed: " + ex.Message);
				}
			}
			adapter = null;
			targets.Clear();
			selectedPart = null;
			selectedModule = null;
			capturedScale = 1f;
			selectedName = null;
			message = null;
			scale = 1f;
			baseDimensionMeters = 0f;
			StateChanged?.Invoke();
		}

		internal static void SetAssemblyMode(bool enabled)
		{
			if (assemblyMode == enabled)
			{
				return;
			}
			ObjectAssemblyPart? previouslySelectedPart = selectedPart;
			float previousScale = selectedModule != null && ScaleRules.IsValid(selectedModule.ScaleData.Scale)
				? selectedModule.ScaleData.Scale
				: scale;
			float previousBaseDimension = baseDimensionMeters;
			assemblyMode = enabled;
			if (previouslySelectedPart != null)
			{
				Select(previouslySelectedPart, forceRefresh: true);
				if (ReferenceEquals(selectedPart, previouslySelectedPart) && selectedModule != null && previousBaseDimension > 0f)
				{
					capturedScale = previousScale;
					scale = previousScale;
					baseDimensionMeters = previousBaseDimension;
					StateChanged?.Invoke();
				}
			}
			else
			{
				StateChanged?.Invoke();
			}
		}

		internal static void SetAttachedPartScaling(bool enabled)
		{
			if (ScalingSettings.ScaleAttachedParts == enabled) return;
			ScalingSettings.SetScaleAttachedParts(enabled);
			if (!assemblyMode && selectedPart != null)
				Select(selectedPart, forceRefresh: true);
			else
				StateChanged?.Invoke();
		}

		internal static void Select(IObjectAssemblyPart selected, bool forceRefresh = false)
		{
			if (selected == null || (!forceRefresh && ReferenceEquals(selected, selectedPart)) || selected is ObjectAssemblyPart { IsFinalized: false })
			{
				return;
			}
			Clear();
			if (!(selected is ObjectAssemblyPart selectedObjectPart))
			{
				return;
			}
			selectedPart = selectedObjectPart;
			selectedName = selectedObjectPart.PartName;
			try
			{
				List<ObjectAssemblyPart> partsToCapture = GetTargetParts(selectedObjectPart);
				partsToCapture.Sort((left, right) => GetPartDepth(left).CompareTo(GetPartDepth(right)));
				foreach (ObjectAssemblyPart part in partsToCapture)
				{
					if (part.PartTransform == null || !part.IsFinalized)
					{
						continue;
					}
					if (!part.TryGetModule<Module_JunkyardScale>(out var module) || module == null)
					{
						module = part.PartTransform.GetComponent<Module_JunkyardScale>();
					}
					if (module == null || module.DataModules == null || !module.DataModules.ContainsKey(typeof(Data_JunkyardScale)))
					{
						if (assemblyMode)
						{
							throw new InvalidOperationException("Assembly contains an unsupported part: " + part.PartName);
						}
						if (ReferenceEquals(part, selectedObjectPart))
						{
							message = "This part is outside the supported categories.";
							StateChanged?.Invoke();
							return;
						}
						continue;
					}
					ScaleHierarchy.ApplyParentHierarchy(part);
					ScaleHierarchy.ApplyLocalScale(part);
					float transformScale = ScaleHierarchy.GetEffectiveScale(part);
					float effectiveScale = module.ScaleData.Scale;
					if (!ScaleRules.IsValid(effectiveScale) || float.IsNaN(effectiveScale) || float.IsInfinity(effectiveScale))
					{
						effectiveScale = transformScale;
					}
					module.ScaleData.CaptureNodeBaselines(part, effectiveScale);
					OabGeometryAdapter partAdapter = OabGeometryAdapter.Capture(part, module.gameObject.transform, effectiveScale, module.ScaleData.Nodes, part.PartTransform);
					float baseDimension = module.ScaleData.BaseDimensionVersion >= 1 && module.ScaleData.BaseDimensionMeters > 0f
						? module.ScaleData.BaseDimensionMeters
						: GetBaseDimensionMeters(part, effectiveScale);
					if (baseDimension <= 0f)
					{
						throw new InvalidOperationException("Could not measure " + part.PartName + " to apply the configured size limits.");
					}
					if (module.ScaleData.BaseDimensionVersion < 1 || module.ScaleData.BaseDimensionMeters <= 0f)
					{
						module.ScaleData.BaseDimensionMeters = baseDimension;
						module.ScaleData.BaseDimensionVersion = 1;
						module.SynchronizeSerializedData(part);
					}
					targets.Add(new ScaleTarget { Part = part, Module = module, Adapter = partAdapter, EffectiveScale = effectiveScale, BaseDimensionMeters = baseDimension });
					if (ReferenceEquals(part, selectedObjectPart))
					{
						selectedModule = module;
						adapter = partAdapter;
						capturedScale = effectiveScale;
						ScalingCameraZoom.UpdatePartScale(part.GlobalId.Guid, effectiveScale, baseDimension * effectiveScale);
						baseDimensionMeters = baseDimension;
					}
				}
				if (selectedModule == null || adapter == null)
				{
					message = "Could not prepare the selected part for scaling.";
					targets.Clear();
					StateChanged?.Invoke();
					return;
				}
				RefreshCameraScaleRangeFromAssembly(selectedObjectPart);
				foreach (ScaleTarget target in targets)
				{
					if (target.Module.ScaleData.GetScalePartProperties() != ScalingSettings.ScalePartProperties)
					{
						target.Module.ScaleData.SetScalePartProperties(ScalingSettings.ScalePartProperties);
						target.Module.SetScale(target.Module.ScaleData.Scale, target.Part);
					}
					target.Adapter.Apply(target.EffectiveScale);
				}
				scale = capturedScale;
				if (assemblyMode)
				{
					message = "Assembly mode: each part scales by the selected part's relative change and clamps at its own size limits.";
				}
				else
				{
					message = null;
				}
				ScalingLog.Debug("[Junkyard Scaling] Selected " + selectedObjectPart.PartName + " mode=" + (assemblyMode ? "assembly" : "part") + " targets=" + targets.Count + " savedScale=" + capturedScale + " transformScale=" + ScaleHierarchy.GetEffectiveScale(selectedObjectPart) + " selectedSize=" + CurrentSizeMeters);
				StateChanged?.Invoke();
			}
			catch (Exception ex)
			{
				targets.Clear();
				adapter = null;
				selectedModule = null;
				message = ex.Message;
				StateChanged?.Invoke();
			}
		}

		private static List<ObjectAssemblyPart> GetTargetParts(ObjectAssemblyPart selected)
		{
			List<ObjectAssemblyPart> parts = new List<ObjectAssemblyPart>();
			if (!assemblyMode)
			{
				parts.Add(selected);
				if (!ScalingSettings.ScaleAttachedParts) return parts;
				foreach (ObjectAssemblyPart candidate in GetCurrentAssemblyParts(selected))
				{
					if (!ReferenceEquals(candidate, selected) && IsAttachmentDescendant(candidate, selected))
						parts.Add(candidate);
				}
				return parts;
			}
			IReadOnlyList<IObjectAssemblyPart>? allParts = GameManager.Instance?.Game?.OAB?.Current?.ActivePartTracker?.PartsMasterList;
			if (allParts != null)
			{
				foreach (IObjectAssemblyPart part in allParts)
				{
					if (part is ObjectAssemblyPart objectPart && !parts.Contains(objectPart))
					{
						parts.Add(objectPart);
					}
				}
			}
			if (parts.Count == 0 && selected.Assembly?.Parts != null)
			{
				foreach (IObjectAssemblyPart part in selected.Assembly.Parts)
				{
					if (part is ObjectAssemblyPart objectPart && !parts.Contains(objectPart))
					{
						parts.Add(objectPart);
					}
				}
			}
			if (!parts.Contains(selected))
			{
				parts.Add(selected);
			}
			return parts;
		}

		private static bool IsAttachmentDescendant(ObjectAssemblyPart candidate, ObjectAssemblyPart ancestor)
		{
			if (candidate.PartTransform != null && ancestor.PartTransform != null && candidate.PartTransform.IsChildOf(ancestor.PartTransform))
				return true;

			IObjectAssemblyPart? parent = candidate.ParentPart;
			for (int depth = 0; depth < 128 && parent is ObjectAssemblyPart parentPart; depth++, parent = parentPart.ParentPart)
			{
				if (ReferenceEquals(parentPart, ancestor)) return true;
			}
			return false;
		}

		private static void RefreshCameraScaleRangeFromAssembly(ObjectAssemblyPart selected)
		{
			List<ScalingCameraZoom.PartScaleInfo> cameraScales = new List<ScalingCameraZoom.PartScaleInfo>();
			IReadOnlyList<IObjectAssemblyPart>? allParts = GameManager.Instance?.Game?.OAB?.Current?.ActivePartTracker?.PartsMasterList;
			if (allParts == null || allParts.Count == 0)
				allParts = selected.Assembly?.Parts;
			if (allParts != null)
			{
				foreach (IObjectAssemblyPart candidate in allParts)
				{
					if (!(candidate is ObjectAssemblyPart part) || part.PartTransform == null) continue;
					if (!part.TryGetModule<Module_JunkyardScale>(out var module) || module == null)
						module = part.PartTransform.GetComponent<Module_JunkyardScale>();
					if (module == null || module.DataModules == null || !module.DataModules.ContainsKey(typeof(Data_JunkyardScale))) continue;
					Data_JunkyardScale data = module.ScaleData;
					if (!ScaleRules.IsValid(data.Scale) || data.Scale <= 1.001f) continue;
					double sizeMeters = data.BaseDimensionVersion >= 1 && data.BaseDimensionMeters > 0f
						? data.BaseDimensionMeters * data.Scale
						: 0.0;
					cameraScales.Add(new ScalingCameraZoom.PartScaleInfo(part.GlobalId.Guid, data.Scale, sizeMeters));
				}
			}
			ScalingCameraZoom.ReplacePartScales(cameraScales);
		}

		internal static (int Found, int Scaled) ScaleSolidFuelBoostersToMaximum()
		{
			if (!HasSelectedPart || selectedPart == null)
			{
				return (0, 0);
			}
			ObjectAssemblyPart originalSelection = selectedPart;
			bool originalAssemblyMode = assemblyMode;
			List<ObjectAssemblyPart> boosters = GetCurrentAssemblyParts(selectedPart)
				.Where(HasSolidFuelResource)
				.ToList();
			if (boosters.Count == 0)
			{
				message = "Seriously?! NO SOLID ROCKET BOOSTERS?!?! HOW COULD YOU???";
				StateChanged?.Invoke();
				return (0, 0);
			}
			boosters.Sort((left, right) => GetPartDepth(left).CompareTo(GetPartDepth(right)));
			int scaledCount = 0;
			try
			{
				assemblyMode = false;
				foreach (ObjectAssemblyPart booster in boosters)
				{
					Select(booster, forceRefresh: true);
					if (!HasSelectedPart)
					{
						continue;
					}
					SetSizeMeters(ScalingSettings.MaxSizeMeters);
					scaledCount++;
				}
			}
			catch (Exception exception)
			{
				UnityEngine.Debug.LogWarning("[Junkyard Scaling] MOAR scaling stopped: " + exception.GetBaseException().Message);
			}
			finally
			{
				assemblyMode = originalAssemblyMode;
				Select(originalSelection, forceRefresh: true);
			}
			message = scaledCount > 0
				? "MOAR! Scaled " + scaledCount + " solid-fuel booster(s) to the configured maximum size."
				: "Solid-fuel boosters were found, but none could be scaled.";
			StateChanged?.Invoke();
			return (boosters.Count, scaledCount);
		}

		private static List<ObjectAssemblyPart> GetCurrentAssemblyParts(ObjectAssemblyPart selected)
		{
			List<ObjectAssemblyPart> parts = new List<ObjectAssemblyPart>();
			IReadOnlyList<IObjectAssemblyPart>? allParts = GameManager.Instance?.Game?.OAB?.Current?.ActivePartTracker?.PartsMasterList;
			if (allParts != null)
			{
				foreach (IObjectAssemblyPart part in allParts)
				{
					if (part is ObjectAssemblyPart objectPart && !parts.Contains(objectPart))
					{
						parts.Add(objectPart);
					}
				}
			}
			if (parts.Count == 0 && selected.Assembly?.Parts != null)
			{
				foreach (IObjectAssemblyPart part in selected.Assembly.Parts)
				{
					if (part is ObjectAssemblyPart objectPart && !parts.Contains(objectPart))
					{
						parts.Add(objectPart);
					}
				}
			}
			if (!parts.Contains(selected))
			{
				parts.Add(selected);
			}
			return parts;
		}

		private static bool HasSolidFuelResource(ObjectAssemblyPart part)
		{
			try
			{
				PartData? definition = part.PartTransform != null
					? part.PartTransform.GetComponent<CorePartData>()?.Core?.data
					: null;
				if (definition?.resourceContainers != null)
				{
					foreach (ContainedResourceDefinition resource in definition.resourceContainers)
					{
						if (IsSolidFuelName(resource.name) && resource.capacityUnits > 0.0)
						{
							return true;
						}
					}
				}
				if (part.TryGetModule<Module_JunkyardScale>(out Module_JunkyardScale module) && module != null && module.ScaleData.Resources != null)
				{
					return module.ScaleData.Resources.Any(resource => resource != null && IsSolidFuelName(resource.Name) && resource.Capacity > 0.0);
				}
			}
			catch (Exception exception)
			{
				UnityEngine.Debug.LogWarning("[Junkyard Scaling] Could not inspect resources on " + part.PartName + ": " + exception.GetBaseException().Message);
			}
			return false;
		}

		private static bool IsSolidFuelName(string? name)
		{
			if (string.IsNullOrWhiteSpace(name)) return false;
			string normalized = new string(name.Where(char.IsLetterOrDigit).ToArray());
			return string.Equals(normalized, "SolidFuel", StringComparison.OrdinalIgnoreCase);
		}

		private static int GetPartDepth(ObjectAssemblyPart part)
		{
			int depth = 0;
			IObjectAssemblyPart? parent = part.ParentPart;
			while (parent is ObjectAssemblyPart objectParent && depth < 256)
			{
				depth++;
				parent = objectParent.ParentPart;
			}
			return depth;
		}

		internal static void SetScale(float value)
		{
			if (!HasSelectedPart)
			{
				return;
			}
			( float Min, float Max ) allowed = GetAllowedScaleRange();
			if (allowed.Min > allowed.Max)
			{
				message = "The configured size limits cannot be applied to the selected part.";
				StateChanged?.Invoke();
				return;
			}
			float clamped = Mathf.Clamp(value, allowed.Min, allowed.Max);
			try
			{
				float assemblyMultiplier = assemblyMode ? clamped / capturedScale : 1f;
				List<float> targetScales = new List<float>(targets.Count);
				foreach (ScaleTarget target in targets)
				{
					float requestedScale = assemblyMode
						? target.EffectiveScale * assemblyMultiplier
						: clamped;
					targetScales.Add(ClampToPartSize(target, requestedScale));
				}
				List<ScalingCameraZoom.PartScaleInfo> cameraScales = new List<ScalingCameraZoom.PartScaleInfo>(targets.Count);
				for (int i = 0; i < targets.Count; i++)
				{
					targets[i].Module.ScaleData.SetScalePartProperties(ScalingSettings.ScalePartProperties);
					targets[i].Module.SetScale(targetScales[i], targets[i].Part);
					cameraScales.Add(new ScalingCameraZoom.PartScaleInfo(targets[i].Part.GlobalId.Guid, targetScales[i], targets[i].BaseDimensionMeters * targetScales[i]));
				}
				ScalingCameraZoom.UpdatePartScales(cameraScales);
				float appliedSelectedScale = clamped;
				for (int i = 0; i < targets.Count; i++)
				{
					// Update the panel's model before the potentially expensive geometry/node pass.
					// If that pass stalls or throws, the readout must still match the applied part data.
					targets[i].EffectiveScale = targets[i].Module.ScaleData.Scale;
					if (ReferenceEquals(targets[i].Part, selectedPart))
					{
						appliedSelectedScale = targets[i].Module.ScaleData.Scale;
					}
				}
				capturedScale = appliedSelectedScale;
				scale = appliedSelectedScale;
				for (int i = 0; i < targets.Count; i++)
				{
					targets[i].Adapter.Apply(targetScales[i]);
				}
				message = null;
			}
			catch (Exception ex)
			{
				if (selectedModule != null && ScaleRules.IsValid(selectedModule.ScaleData.Scale))
				{
					scale = selectedModule.ScaleData.Scale;
					capturedScale = scale;
				}
				foreach (ScaleTarget target in targets)
				{
					if (ScaleRules.IsValid(target.Module.ScaleData.Scale))
					{
						target.EffectiveScale = target.Module.ScaleData.Scale;
					}
				}
				message = ex.Message;
				UnityEngine.Debug.LogWarning("[Junkyard Scaling] Geometry update failed after applying scale data part=" + (selectedPart?.PartName ?? "<none>") + " scale=" + scale + ": " + ex.GetBaseException().Message);
			}
			StateChanged?.Invoke();
		}

		internal static void SetSizeMeters(float meters)
		{
			if (!HasSelectedPart || baseDimensionMeters <= 0f || float.IsNaN(meters) || float.IsInfinity(meters)) return;
			SetScale(meters / baseDimensionMeters);
		}

		internal static void AdjustScaleByMeters(float meters)
		{
			if (!HasSelectedPart || selectedPart == null || baseDimensionMeters <= 0f || Math.Abs(meters) < 0.0001f)
			{
				return;
			}
			// Use the saved unscaled dimension. Redux can cache collider bounds across
			// scale-only changes, which makes a fresh bounds read report stock size.
			SetScale(scale + meters / baseDimensionMeters);
		}

		private static float GetBaseDimensionMeters(ObjectAssemblyPart part, float effectiveScale)
		{
			if (effectiveScale <= 0f || !ScaleRules.IsValid(effectiveScale)) return 0f;
			try
			{
				BoundsDirtyField?.SetValue(part, true);
			}
			catch
			{
			}
			Bounds bounds = default;
			part.GetPartBounds(ref bounds);
			Vector3 dimensions = bounds.size;
			float dimension = Mathf.Max(dimensions.x, Mathf.Max(dimensions.y, dimensions.z)) / effectiveScale;
			return !float.IsNaN(dimension) && !float.IsInfinity(dimension) && dimension > 0.000001f ? dimension : 0f;
		}

		private static (float Min, float Max) GetAllowedScaleRange()
		{
			return GetPartScaleRange(baseDimensionMeters);
		}

		internal static void SetPartPropertiesEnabled(bool enabled)
		{
			ScalingSettings.SetScalePartProperties(enabled);
			if (HasSelectedPart)
			{
				try
				{
					foreach (ScaleTarget target in targets)
					{
						target.Module.ScaleData.SetScalePartProperties(enabled);
						target.Module.SetScale(target.Module.ScaleData.Scale, target.Part);
					}
					message = enabled
						? "Resources, mass, engine thrust, decoupler impulse, and structural limits now scale with size where supported."
						: "Physical properties are reset to their original values; geometry still scales.";
				}
				catch (Exception exception)
				{
					message = "Could not update part properties: " + exception.Message;
				}
			}
			StateChanged?.Invoke();
		}

		private static (float Min, float Max) GetPartScaleRange(float partBaseDimension)
		{
			float minimum = (float)ScaleRules.MinimumLinear;
			float maximum = (float)ScaleRules.MaximumLinear;
			if (partBaseDimension > 0f)
			{
				minimum = Mathf.Max(minimum, ScalingSettings.MinSizeMeters / partBaseDimension);
				maximum = Mathf.Min(maximum, ScalingSettings.MaxSizeMeters / partBaseDimension);
			}
			return (minimum, maximum);
		}

		private static float ClampToPartSize(ScaleTarget target, float requestedScale)
		{
			( float Min, float Max ) limits = GetPartScaleRange(target.BaseDimensionMeters);
			if (limits.Min > limits.Max) return Mathf.Clamp(requestedScale, (float)ScaleRules.MinimumLinear, (float)ScaleRules.MaximumLinear);
			return Mathf.Clamp(requestedScale, limits.Min, limits.Max);
		}

		internal static void ResetScale()
		{
			if (HasSelectedPart)
			{
				SetScale(1f);
			}
			else
			{
				Clear();
			}
		}

		private static void LogTransformTree(Transform current, int depth, ref int logged, string partName)
		{
			if (current == null || logged >= 48)
			{
				return;
			}
			logged++;
			int num = current.GetComponents<Renderer>().Length;
			int num2 = current.GetComponents<MeshFilter>().Length;
			ScalingLog.Debug("[Junkyard Scaling] Visual tree part=" + partName + " depth=" + depth + " name=" + current.name + " localScale=" + current.localScale.ToString() + " worldScale=" + current.lossyScale.ToString() + " renderers=" + num + " meshes=" + num2);
			if (depth >= 4)
			{
				return;
			}
			for (int i = 0; i < current.childCount; i++)
			{
				if (logged >= 48)
				{
					break;
				}
				LogTransformTree(current.GetChild(i), depth + 1, ref logged, partName);
			}
		}

	}
	public readonly struct ScaleRules
	{
		public const double RcsThrustMultiplier = 2.0;

		public const double JointStressToleranceMultiplier = 2.0;

		public const double WheelStressToleranceMultiplier = 8.0;

		public double Linear { get; }

		public double Area => Linear * Linear;

		public double Volume => Area * Linear;

		public ScaleRules(double linear)
		{
			if (!IsValid(linear))
			{
				throw new ArgumentOutOfRangeException("linear", "Scale must be between 0.000001 and 100,000,000,000.");
			}
			Linear = linear;
		}

		public const double MinimumLinear = 0.000001;
		public const double MaximumLinear = 100000000000.0;

		public static bool IsValid(double linear) => !double.IsNaN(linear) && !double.IsInfinity(linear) && linear >= MinimumLinear && linear <= MaximumLinear;

		public double ScaleLength(double original)
		{
			return original * Linear;
		}

		public double ScaleArea(double original)
		{
			return original * Area;
		}

		public double ScaleVolume(double original)
		{
			return original * Volume;
		}
	}
	internal static class TankModuleInstaller
	{
		public static void Attach(GameObject prefab, PartCore core)
		{
			if (prefab == null || core?.data == null)
			{
				return;
			}
			List<SerializedPartModule> serializedPartModules = core.data.serializedPartModules;
			if (serializedPartModules == null || !serializedPartModules.Exists((SerializedPartModule m) => m.BehaviourType == typeof(Module_JunkyardScale)))
			{
				TankPhysicalSnapshot tankPhysicalSnapshot = new TankPhysicalSnapshot(core.data);
				Data_JunkyardScale data_JunkyardScale = new Data_JunkyardScale
				{
					VisualScale = 1f,
					VisualScaleVersion = 1
				};
				data_JunkyardScale.CaptureResources(core.data);
				tankPhysicalSnapshot.CaptureNodeBaselines(data_JunkyardScale);
				core.data = tankPhysicalSnapshot.CreateOwnedDefinition(1.0);
				PartData data = core.data;
				if (data.serializedPartModules == null)
				{
					data.serializedPartModules = new List<SerializedPartModule>();
				}
				SerializedPartModule item = new SerializedPartModule
				{
					Name = "PartComponentModule_JunkyardScale",
					BehaviourType = typeof(Module_JunkyardScale),
					ComponentType = typeof(PartComponentModule_JunkyardScale),
					ModuleData = new List<SerializedModuleData>
					{
						SerializedModuleData.Snapshot(data_JunkyardScale)
					}
				};
				Module_JunkyardScale module_JunkyardScale = prefab.AddComponent<Module_JunkyardScale>();
				module_JunkyardScale.DataModules = new ModuleDataList();
				module_JunkyardScale.DataModules.Add(typeof(Data_JunkyardScale), data_JunkyardScale);
				core.data.serializedPartModules.Add(item);
			}
		}
	}
	[HarmonyPatch(typeof(ObjectAssemblyPart), "FinalizeModules")]
	internal static class TankModulePatch
	{
		private static void Postfix(ObjectAssemblyPart __instance, GameObject __0)
		{
			if (__0 == null)
			{
				return;
			}
			Module_JunkyardScale component = __0.GetComponent<Module_JunkyardScale>();
			if (!(component == null) && __instance.Modules != null && !__instance.TryGetModule<Module_JunkyardScale>(out var _))
			{
				__instance.Modules[typeof(PartComponentModule_JunkyardScale)] = component;
				((IObjectAssemblyPartModule)component).OABPart = __instance;
				if (!component.IsInitialized)
				{
					component.Init();
				}
			}
		}

		private static void Prefix(ObjectAssemblyPart __instance, GameObject __0)
		{
			if (__0 == null)
			{
				return;
			}
			PartCore partCore = __0.GetComponent<CorePartData>()?.Core;
			if (partCore?.data == null || __0.GetComponent<Module_JunkyardScale>() != null)
			{
				return;
			}
			try
			{
				TankModuleInstaller.Attach(__0, partCore);
				List<SerializedPartModule> rawPartModules = __instance.RawPartModules;
				if (rawPartModules == null || partCore.data.serializedPartModules == null)
				{
					return;
				}
				foreach (SerializedPartModule serializedPartModule in partCore.data.serializedPartModules)
				{
					if (!(serializedPartModule.BehaviourType != typeof(Module_JunkyardScale)))
					{
						if (!rawPartModules.Exists((SerializedPartModule m) => m.BehaviourType == typeof(Module_JunkyardScale)))
						{
							rawPartModules.Add(serializedPartModule);
						}
						break;
					}
				}
			}
			catch (Exception ex)
			{
				UnityEngine.Debug.LogWarning("[Junkyard Scaling] Module attachment failed: " + ex.Message);
			}
		}
	}
	[HarmonyPatch(typeof(Module_ResourceCapacities), "OnInitialize")]
	internal static class ResourceCapacitySliderRangeInitPatch
	{
		private static void Postfix(Module_ResourceCapacities __instance)
		{
			ResourceCapacitySliderRange.Refresh(__instance, logChanges: false);
		}
	}
	[HarmonyPatch(typeof(Module_ResourceCapacities), "OnContainerChanged")]
	internal static class ResourceCapacitySliderRangeUpdatePatch
	{
		private static void Postfix(Module_ResourceCapacities __instance)
		{
			ResourceCapacitySliderRange.Refresh(__instance, logChanges: true);
		}
	}
	internal static class ResourceCapacitySliderRange
	{
		private static readonly FieldInfo? ContainerField = AccessTools.Field(typeof(Module_ResourceCapacities), "_container");

		private static readonly FieldInfo? AmountPropertiesField = AccessTools.Field(typeof(Module_ResourceCapacities), "_amountProperties");

		private static readonly ConditionalWeakTable<Module_ResourceCapacities, Dictionary<ResourceDefinitionID, double>> LastRanges = new ConditionalWeakTable<Module_ResourceCapacities, Dictionary<ResourceDefinitionID, double>>();

		private static bool loggedFailure;

		internal static void Refresh(Module_ResourceCapacities module, bool logChanges)
		{
			try
			{
				if (module == null || ContainerField?.GetValue(module) is not IResourceContainer container || AmountPropertiesField?.GetValue(module) is not List<(ResourceDefinitionID, ModuleProperty<float>)> amountProperties)
				{
					return;
				}
				Data_ResourceCapacities data = module.DataResourceCapacities;
				if (data == null)
				{
					return;
				}
				Dictionary<ResourceDefinitionID, double> previousRanges = LastRanges.GetOrCreateValue(module);
				foreach ((ResourceDefinitionID id, ModuleProperty<float> property) in amountProperties)
				{
					double capacity = container.GetResourceCapacityUnits(id);
					if (capacity <= 0.0 || double.IsNaN(capacity) || double.IsInfinity(capacity))
					{
						continue;
					}
					bool changed = !previousRanges.TryGetValue(id, out double previous) || Math.Abs(previous - capacity) > Math.Max(0.000001, Math.Abs(capacity) * 0.000000001);
					if (!changed)
					{
						continue;
					}
					data.SetRange(property, 0.0, capacity, capacity / 10.0);
					previousRanges[id] = capacity;
					if (logChanges)
					{
						ScalingLog.Debug("[Junkyard Scaling] Refreshed fuel slider range resource=" + id + " max=" + capacity.ToString("G8"));
					}
				}
			}
			catch (Exception ex)
			{
				if (!loggedFailure)
				{
					loggedFailure = true;
					UnityEngine.Debug.LogWarning("[Junkyard Scaling] Could not refresh resource slider ranges: " + ex);
				}
			}
		}
	}
	public sealed class TankPhysicalSnapshot
	{
		private readonly struct ResourceBaseline(ContainedResourceDefinition resource)
		{
			public readonly string Name = resource.name;

			public readonly double Capacity = resource.capacityUnits;

			public readonly double Initial = resource.initialUnits;

			public readonly bool NonStageable = resource.NonStageable;

			public ContainedResourceDefinition Scale(double volume)
			{
				return new ContainedResourceDefinition(Capacity * volume, Name)
				{
					initialUnits = Initial * volume,
					NonStageable = NonStageable
				};
			}
		}

		private readonly double mass;

		private readonly double cost;

		private readonly double crashTolerance;

		private readonly double breakingForce;

		private readonly double breakingTorque;

		private readonly PartData sourceDefinition;

		public double OriginalMass => mass;

		public double OriginalCrashTolerance => crashTolerance;

		public double OriginalBreakingForce => breakingForce;

		public double OriginalBreakingTorque => breakingTorque;

		private readonly List<ResourceBaseline> resources = new List<ResourceBaseline>();

		private static readonly MethodInfo MemberwiseCloneMethod = typeof(object).GetMethod("MemberwiseClone", BindingFlags.Instance | BindingFlags.NonPublic)!;

		private static bool loggedModuleScaleFailure;

		public TankPhysicalSnapshot(PartData source)
		{
			if (source == null)
			{
				throw new ArgumentNullException("source");
			}
			sourceDefinition = source;
			mass = source.mass;
			cost = source.cost;
			crashTolerance = source.crashTolerance;
			breakingForce = source.breakingForce;
			breakingTorque = source.breakingTorque;
			if (source.resourceContainers == null)
			{
				return;
			}
			foreach (ContainedResourceDefinition resourceContainer in source.resourceContainers)
			{
				if (resourceContainer != null)
				{
					resources.Add(new ResourceBaseline(resourceContainer));
				}
			}
		}

		public void CaptureNodeBaselines(Data_JunkyardScale target)
		{
			if (target == null || target.NodeBaselineVersion >= 1 || sourceDefinition.attachNodes == null)
			{
				return;
			}
			target.Nodes = new List<Data_JunkyardScale.NodeBaseline>(sourceDefinition.attachNodes.Count);
			foreach (AttachNodeDefinition attachNode in sourceDefinition.attachNodes)
			{
				target.Nodes.Add(new Data_JunkyardScale.NodeBaseline
				{
					Tag = (attachNode.nodeID ?? ""),
					Position = attachNode.position
				});
			}
			if (target.Nodes.Count > 0)
			{
				target.NodeBaselineVersion = 1;
			}
		}

		public int CaptureModuleFieldBaselines(Data_JunkyardScale target)
		{
			if (target == null || sourceDefinition.serializedPartModules == null) return 0;
			if (target.ModuleFieldBaselines == null) target.ModuleFieldBaselines = new List<Data_JunkyardScale.ModuleFieldBaseline>();
			int captured = ModuleFieldScaling.Capture(sourceDefinition.serializedPartModules, target.ModuleFieldBaselines);
			target.ModuleFieldBaselineVersion = Math.Max(target.ModuleFieldBaselineVersion, 2);
			return captured;
		}

		public double ScaledMass(double scale)
		{
			return new ScaleRules(scale).ScaleVolume(mass);
		}

		public double ScaledCost(double scale)
		{
			return new ScaleRules(scale).ScaleVolume(cost);
		}

		public List<ContainedResourceDefinition> ScaledResources(double scale)
		{
			double volume = new ScaleRules(scale).Volume;
			List<ContainedResourceDefinition> list = new List<ContainedResourceDefinition>(resources.Count);
			foreach (ResourceBaseline resource in resources)
			{
				list.Add(resource.Scale(volume));
			}
			return list;
		}

		public void ApplyToOwnedDefinition(PartData target, double scale, bool scalePartProperties = true, Data_JunkyardScale? scaleData = null)
		{
			if (target == null)
			{
				throw new ArgumentNullException("target");
			}
			if (target == sourceDefinition)
			{
				throw new InvalidOperationException("Refusing to modify the source definition.");
			}
			double propertyVolume = scalePartProperties ? new ScaleRules(scale).Volume : 1.0;
			double linear = new ScaleRules(scale).Linear;
			List<ContainedResourceDefinition> resourceContainers = ScaledResources(scalePartProperties ? scale : 1.0);
			target.mass = (float)(mass * propertyVolume);
			double scaledCost = cost * propertyVolume;
			if (double.IsNaN(scaledCost))
			{
				target.cost = (int)Math.Round(cost, MidpointRounding.AwayFromZero);
			}
			else if (scaledCost >= int.MaxValue)
			{
				target.cost = int.MaxValue;
			}
			else if (scaledCost <= int.MinValue)
			{
				target.cost = int.MinValue;
			}
			else
			{
				target.cost = (int)Math.Round(scaledCost, MidpointRounding.AwayFromZero);
			}
			target.crashTolerance = crashTolerance * (scalePartProperties ? linear : 1.0);
			double forceExponent = ModuleFieldScaling.HasWheelModule(sourceDefinition.serializedPartModules) ? 3.0 : 2.0;
			double forceTolerance = ModuleFieldScaling.HasWheelModule(sourceDefinition.serializedPartModules) ? ScaleRules.WheelStressToleranceMultiplier : ScaleRules.JointStressToleranceMultiplier;
			target.breakingForce = breakingForce * (scalePartProperties ? forceTolerance * Math.Pow(linear, forceExponent) : 1.0);
			double torqueTolerance = ModuleFieldScaling.HasWheelModule(sourceDefinition.serializedPartModules) ? ScaleRules.WheelStressToleranceMultiplier : ScaleRules.JointStressToleranceMultiplier;
			target.breakingTorque = breakingTorque * (scalePartProperties ? torqueTolerance * linear * linear * linear : 1.0);
			target.resourceContainers = resourceContainers;
			target.serializedPartModules = CloneSerializedModules(sourceDefinition.serializedPartModules, propertyVolume, propertyVolume, scalePartProperties, scaleData, scale);
			if (sourceDefinition.attachNodes != null)
			{
				target.attachNodes = new List<AttachNodeDefinition>(sourceDefinition.attachNodes);
				for (int i = 0; i < target.attachNodes.Count; i++)
				{
					AttachNodeDefinition value = target.attachNodes[i];
					value.position *= linear;
					target.attachNodes[i] = value;
				}
			}
			target.coMassOffset *= (float)linear;
		}

		public PartData CreateOwnedDefinition(double scale, bool scalePartProperties = true, Data_JunkyardScale? scaleData = null)
		{
			PartData partData = (PartData)(typeof(object).GetMethod("MemberwiseClone", BindingFlags.Instance | BindingFlags.NonPublic) ?? throw new InvalidOperationException("Cannot clone part definition.")).Invoke(sourceDefinition, null);
			ApplyToOwnedDefinition(partData, scale, scalePartProperties, scaleData);
			return partData;
		}

		private static List<SerializedPartModule>? CloneSerializedModules(List<SerializedPartModule>? source, double thrustMultiplier, double impulseMultiplier, bool scalePartProperties, Data_JunkyardScale? scaleData, double scale)
		{
			if (source == null) return null;
			List<SerializedPartModule> clonedModules = new List<SerializedPartModule>(source.Count);
			foreach (SerializedPartModule sourceModule in source)
			{
				SerializedPartModule clonedModule = sourceModule;
				if (sourceModule.ModuleData != null)
				{
					List<SerializedModuleData> clonedData = new List<SerializedModuleData>(sourceModule.ModuleData);
					if (scalePartProperties)
					{
						for (int i = 0; i < clonedData.Count; i++)
						{
							try
							{
								if (clonedData[i].DataObject is Data_Decouple sourceDecouple)
								{
									Data_Decouple clonedDecouple = new Data_Decouple();
									clonedDecouple.Copy(sourceDecouple);
									clonedDecouple.IsStageable = sourceDecouple.IsStageable;
									clonedDecouple.isOmniDecoupler = sourceDecouple.isOmniDecoupler;
									clonedDecouple.automaticDir = sourceDecouple.automaticDir;
									clonedDecouple.explosiveNodeID = sourceDecouple.explosiveNodeID;
									clonedDecouple.anchorName = sourceDecouple.anchorName;
									clonedDecouple.ejectionForce = sourceDecouple.ejectionForce * (float)impulseMultiplier;
									float sourceImpulse = sourceDecouple.EjectionImpulse.GetValue();
									if (float.IsNaN(sourceImpulse) || float.IsInfinity(sourceImpulse) || sourceImpulse < 0f)
									{
										sourceImpulse = sourceDecouple.ejectionForce;
									}
									clonedDecouple.EjectionImpulse.SetValue(sourceImpulse * (float)impulseMultiplier);
									clonedData[i] = SerializedModuleData.Snapshot(clonedDecouple);
									continue;
								}
								if (clonedData[i].DataObject is not Data_Engine sourceEngine) continue;
								Data_Engine clonedEngine = new Data_Engine();
								clonedEngine.Copy(sourceEngine);
								clonedEngine.MinFuelFlow = sourceEngine.MinFuelFlow * (float)thrustMultiplier;
								clonedEngine.MaxFuelFlow = sourceEngine.MaxFuelFlow * (float)thrustMultiplier;
								if (sourceEngine.engineModes != null)
								{
									Data_Engine.EngineMode[] clonedModes = new Data_Engine.EngineMode[sourceEngine.engineModes.Length];
									for (int modeIndex = 0; modeIndex < sourceEngine.engineModes.Length; modeIndex++)
									{
										Data_Engine.EngineMode? sourceMode = sourceEngine.engineModes[modeIndex];
										if (sourceMode == null) continue;
										Data_Engine.EngineMode clonedMode = (Data_Engine.EngineMode)MemberwiseCloneMethod.Invoke(sourceMode, null)!;
										clonedMode.minThrust *= (float)thrustMultiplier;
										clonedMode.maxThrust *= (float)thrustMultiplier;
										clonedModes[modeIndex] = clonedMode;
									}
									clonedEngine.engineModes = clonedModes;
								}
								clonedData[i] = SerializedModuleData.Snapshot(clonedEngine);
								continue;
							}
							catch (Exception exception)
							{
								if (!loggedModuleScaleFailure)
								{
									loggedModuleScaleFailure = true;
									UnityEngine.Debug.LogWarning("[Junkyard Scaling] Could not scale serialized module properties: " + exception.Message);
								}
							}
						}
					}
					clonedModule.ModuleData = clonedData;
				}
				if (scaleData != null && scaleData.ModuleFieldBaselines != null && scaleData.ModuleFieldBaselines.Count > 0)
				{
					List<SerializedPartModule> oneModule = new List<SerializedPartModule> { clonedModule };
					if (ModuleFieldScaling.ApplyToSerializedModules(oneModule, scaleData, scale, scalePartProperties)) clonedModule = oneModule[0];
				}
				clonedModules.Add(clonedModule);
			}
			return clonedModules;
		}
	}
	public sealed class TankScalePlan
	{
		public double Linear { get; }

		public double DryMass { get; }

		public double Capacity { get; }

		public double Cost { get; }

		public TankScalePlan(double scale, double originalDryMass, double originalCapacity, double originalCost)
		{
			ScaleRules scaleRules = new ScaleRules(scale);
			Validate(originalDryMass, "originalDryMass");
			Validate(originalCapacity, "originalCapacity");
			Validate(originalCost, "originalCost");
			Linear = scaleRules.Linear;
			DryMass = scaleRules.ScaleVolume(originalDryMass);
			Capacity = scaleRules.ScaleVolume(originalCapacity);
			Cost = scaleRules.ScaleVolume(originalCost);
		}

		private static void Validate(double value, string name)
		{
			if (double.IsNaN(value) || double.IsInfinity(value) || value < 0.0)
			{
				throw new ArgumentOutOfRangeException(name);
			}
		}
	}
}















