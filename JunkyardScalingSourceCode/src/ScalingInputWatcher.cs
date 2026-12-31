using UnityEngine;

namespace JunkyardScaling;

/// <summary>
/// Tracks Redux's part-under-cursor target while the scaling panel is open.
/// </summary>
internal sealed class ScalingInputWatcher : MonoBehaviour
{
	private void Update()
	{
		if (Input.GetKeyDown(KeyCode.J))
		{
			ReduxPlugin.ToggleScalingPanelFromHotkey();
		}
		ScalingPanelWindow.UpdateCursorTarget();
	}
}
