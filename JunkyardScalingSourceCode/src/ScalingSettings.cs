using System;
using UnityEngine;

namespace JunkyardScaling;

internal static class ScalingSettings
{
	private const string MinSizeKey = "JunkyardScaling.MinSizeMeters";
	private const string MaxSizeKey = "JunkyardScaling.MaxSizeMeters";
	private const string MaxStepKey = "JunkyardScaling.MaxStepMeters.v2";
	private const string ScalePartPropertiesKey = "JunkyardScaling.ScalePartProperties";
	private const string DisableVabAssemblySizeLimitKey = "JunkyardScaling.DisableVabAssemblySizeLimit";
	private static bool loaded;
	private static float minSizeMeters = 0.1f;
	private static float maxSizeMeters = 50f;
	private static float maxStepMeters = 500f;
	private static bool scalePartProperties = true;
	private static bool disableVabAssemblySizeLimit;

	internal static event Action? Changed;
	internal static float MinSizeMeters { get { EnsureLoaded(); return minSizeMeters; } }
	internal static float MaxSizeMeters { get { EnsureLoaded(); return maxSizeMeters; } }
	internal static float MaxStepMeters { get { EnsureLoaded(); return maxStepMeters; } }
	internal static bool ScalePartProperties { get { EnsureLoaded(); return scalePartProperties; } }
	internal static bool DisableVabAssemblySizeLimit { get { EnsureLoaded(); return disableVabAssemblySizeLimit; } }
	internal const float HardMinSizeMeters = 0.1f;
	internal const float HardMaxSizeMeters = 100000f;
	internal const float MinStepMeters = 0.01f;
	internal const float HardMaxStepMeters = 500f;

	internal static bool SetMinSizeMeters(float value)
	{
		EnsureLoaded();
		if (!IsFinite(value) || value < HardMinSizeMeters || value >= maxSizeMeters) return false;
		minSizeMeters = value;
		Save(MinSizeKey, value);
		Changed?.Invoke();
		return true;
	}

	internal static bool SetMaxSizeMeters(float value)
	{
		EnsureLoaded();
		if (!IsFinite(value) || value <= minSizeMeters || value > HardMaxSizeMeters) return false;
		maxSizeMeters = value;
		Save(MaxSizeKey, value);
		Changed?.Invoke();
		return true;
	}

	internal static bool SetMaxStepMeters(float value)
	{
		EnsureLoaded();
		if (!IsFinite(value) || value < MinStepMeters || value > HardMaxStepMeters) return false;
		maxStepMeters = value;
		Save(MaxStepKey, value);
		Changed?.Invoke();
		return true;
	}

	internal static void SetScalePartProperties(bool value)
	{
		EnsureLoaded();
		scalePartProperties = value;
		PlayerPrefs.SetInt(ScalePartPropertiesKey, value ? 1 : 0);
		PlayerPrefs.Save();
		Changed?.Invoke();
	}

	internal static void SetDisableVabAssemblySizeLimit(bool value)
	{
		EnsureLoaded();
		disableVabAssemblySizeLimit = value;
		PlayerPrefs.SetInt(DisableVabAssemblySizeLimitKey, value ? 1 : 0);
		PlayerPrefs.Save();
		ScalingLog.Debug("[Junkyard Scaling] Disable VAB assembly size limit=" + value);
		Changed?.Invoke();
	}

	private static void EnsureLoaded()
	{
		if (loaded) return;
		loaded = true;
		minSizeMeters = Mathf.Clamp(PlayerPrefs.GetFloat(MinSizeKey, 0.1f), HardMinSizeMeters, HardMaxSizeMeters);
		maxSizeMeters = Mathf.Clamp(PlayerPrefs.GetFloat(MaxSizeKey, 50f), minSizeMeters + 0.001f, HardMaxSizeMeters);
		maxStepMeters = Mathf.Clamp(PlayerPrefs.GetFloat(MaxStepKey, HardMaxStepMeters), MinStepMeters, HardMaxStepMeters);
		scalePartProperties = PlayerPrefs.GetInt(ScalePartPropertiesKey, 1) != 0;
		disableVabAssemblySizeLimit = PlayerPrefs.GetInt(DisableVabAssemblySizeLimitKey, 0) != 0;
	}

	private static void Save(string key, float value)
	{
		PlayerPrefs.SetFloat(key, value);
		PlayerPrefs.Save();
	}

	private static bool IsFinite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
}

