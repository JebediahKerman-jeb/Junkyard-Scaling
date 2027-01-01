using HarmonyLib;
using KSP.Game;
using KSP.OAB;
using UnityEngine;

namespace JunkyardScaling;

internal static class VabEnvironmentVisibility
{
	private static IObjectAssemblyEnvironment? hiddenEnvironment;
	private const float BuildAreaBoundaryExpansion = 1000f;
	private static Transform? expandedBuildAreaTransform;
	private static IObjectAssemblyEnvironment? hiddenBuildAreaEnvironment;
	private static Vector3 originalBuildAreaScale;

	internal static void ApplyCurrent()
	{
		ObjectAssemblyBuilder? builder = GameManager.Instance?.Game?.OAB?.Current;
		Apply(builder?.CurrentEnvironment, ScalingSettings.HideVabEnvironment);
	}

	internal static void Apply(IObjectAssemblyEnvironment? environment, bool hide)
	{
		if (hiddenEnvironment != null && (!hide || !ReferenceEquals(hiddenEnvironment, environment)))
		{
			Restore();
		}

		if (!hide || environment == null) return;

		try
		{
			environment.HideEnvironmentObjects();
			hiddenEnvironment = environment;
			ExpandBuildAreaBoundary(environment);
		}
		catch (System.Exception exception)
		{
			UnityEngine.Debug.LogWarning("[Junkyard Scaling] Could not hide the VAB environment: " + exception.GetBaseException().Message);
		}
	}

	internal static void Restore()
	{
		IObjectAssemblyEnvironment? environment = hiddenEnvironment;
		hiddenEnvironment = null;
		if (environment != null)
		{
			try
			{
				environment.ShowEnvironmentObjects();
			}
			catch (System.Exception exception)
			{
				UnityEngine.Debug.LogWarning("[Junkyard Scaling] Could not restore the VAB environment: " + exception.GetBaseException().Message);
			}
		}
		RestoreBuildAreaBoundary();
	}

	internal static bool ShouldSuppressEnvironmentShow(IObjectAssemblyEnvironment environment)
	{
		return ScalingSettings.HideVabEnvironment && ReferenceEquals(hiddenEnvironment, environment);
	}

	private static void ExpandBuildAreaBoundary(IObjectAssemblyEnvironment environment)
	{
		if (expandedBuildAreaTransform != null && !ReferenceEquals(hiddenBuildAreaEnvironment, environment))
		{
			RestoreBuildAreaBoundary();
		}

		try
		{
			Collider? collider = environment.BuildAreaBounds();
			if (collider == null) return;
			Transform boundary = collider.transform;
			if (!ReferenceEquals(expandedBuildAreaTransform, boundary))
			{
				expandedBuildAreaTransform = boundary;
				hiddenBuildAreaEnvironment = environment;
				originalBuildAreaScale = boundary.localScale;
			}
			boundary.localScale = originalBuildAreaScale * BuildAreaBoundaryExpansion;
		}
		catch (System.Exception exception)
		{
			Debug.LogWarning("[Junkyard Scaling] Could not expand the VAB build-area camera boundary: " + exception.GetBaseException().Message);
		}
	}

	private static void RestoreBuildAreaBoundary()
	{
		Transform? boundary = expandedBuildAreaTransform;
		expandedBuildAreaTransform = null;
		hiddenBuildAreaEnvironment = null;
		if (boundary != null) boundary.localScale = originalBuildAreaScale;
	}
}

[HarmonyPatch(typeof(ObjectAssemblyBuilder), "set_CurrentEnvironment")]
internal static class ApplyVabEnvironmentVisibilityOnChangePatch
{
	private static void Postfix(ObjectAssemblyBuilder __instance)
	{
		VabEnvironmentVisibility.Apply(__instance.CurrentEnvironment, ScalingSettings.HideVabEnvironment);
	}
}

[HarmonyPatch(typeof(ObjectAssemblyCameraManager), "Initialize")]
internal static class ApplyVabCameraBoundaryOnInitializePatch
{
	private static void Postfix()
	{
		VabEnvironmentVisibility.ApplyCurrent();
	}
}

[HarmonyPatch(typeof(ObjectAssemblyCameraManager), nameof(ObjectAssemblyCameraManager.SetOrthoMode))]
internal static class KeepVabEnvironmentHiddenInOrthoModePatch
{
	private static void Postfix()
	{
		VabEnvironmentVisibility.ApplyCurrent();
	}
}

[HarmonyPatch(typeof(ObjectAssemblyEnvironment), "ShowEnvironmentObjects")]
internal static class PreventReduxFromRestoringHiddenVabEnvironmentPatch
{
	private static bool Prefix(ObjectAssemblyEnvironment __instance)
	{
		return !VabEnvironmentVisibility.ShouldSuppressEnvironmentShow(__instance);
	}
}

