using System;
using UitkForKsp2.API;
using UnityEngine;
using UnityEngine.UIElements;

namespace JunkyardScaling;

/// <summary>
/// Owns the scale tool window. Keep visual construction here and feature logic in
/// focused section builders so later controls can be added without expanding one
/// monolithic UI method.
/// </summary>
internal static class ScalingPanelWindow
{
	private static PanelRenderer? renderer;
	private static VisualElement? windowRoot;
	private static ScrollView? contentScroll;
	private static Label? partNameLabel;
	private static Label? partStatusLabel;
	private static Label? scaleReadoutLabel;
	private static Label? scaleFactorLabel;
	private static Label? resourcesLabel;
	private static Label? messageLabel;
	private static Slider? scaleSlider;
	private static TextField? scaleField;
	private static Button? resetButton;
	private static Button? partModeButton;
	private static Button? assemblyModeButton;
	private static Label? scopeStatusLabel;
	private static Slider? snapSlider;
	private static FloatField? snapField;
	private static Button? snapDownButton;
	private static Button? snapUpButton;
	private static Label? snapReadoutLabel;
	private static FloatField? minSizeField;
	private static FloatField? maxSizeField;
	private static FloatField? maxStepField;
	private static Toggle? scalePartPropertiesToggle;
	private static Toggle? scaleAttachedPartsToggle;
	private static Toggle? disableVabAssemblySizeLimitToggle;
	private static Toggle? hideVabEnvironmentToggle;
	private static Toggle? extendFlightRenderDistanceToggle;
	private static Toggle? advancedSettingsToggle;
	private static VisualElement? advancedSettingsContent;
	private static bool advancedSettingsOpen;
	private static float snapMeters = 0.1f;
	private static bool refreshing;
	private static bool scaleSliderUserInput;

	internal static bool IsVisible => renderer != null && renderer.enabled;

	internal static void Create()
	{
		Dispose();

		VisualElement root = BuildRoot();
		windowRoot = root;
		WindowOptions options = WindowOptions.Default;
		options.WindowId = "JunkyardScaling.ScaleWindow";
		options.UseStockScale = true;
		options.IsHidingEnabled = true;
		options.BringToFrontOnPointerDown = true;
		options.BlockGameInput = true;
		options.DisableGameInputForTextFields = true;

		MoveOptions move = MoveOptions.Default;
		move.IsMovingEnabled = true;
		move.CheckScreenBounds = true;
		move.HandleElementName = "jk-titlebar";
		options.MoveOptions = move;

		ResizeOptions resize = ResizeOptions.Default;
		resize.IsResizingEnabled = true;
		resize.CheckScreenBounds = true;
		resize.MinWidth = 470f;
		resize.MinHeight = 260f;
		options.ResizeOptions = resize;

		renderer = Window.Create(options, root);
		renderer.gameObject.AddComponent<ScalingInputWatcher>();
		renderer.EnableUiSounds();
		renderer.enabled = false;
		ScalePreview.StateChanged += Refresh;
		ScalingSettings.Changed += Refresh;
		Refresh();
	}

	internal static void SetVisible(bool visible)
	{
		if (!visible) scaleSliderUserInput = false;
		if (renderer != null)
		{
			renderer.enabled = visible;
		}
	}

	internal static void Dispose()
	{
		ScalePreview.StateChanged -= Refresh;
		ScalingSettings.Changed -= Refresh;
		if (renderer != null)
		{
			UnityEngine.Object.Destroy(renderer.gameObject);
			 renderer = null;
		}
		partNameLabel = null;
		windowRoot = null;
		contentScroll = null;
		partStatusLabel = null;
		scaleReadoutLabel = null;
		scaleFactorLabel = null;
		resourcesLabel = null;
		messageLabel = null;
		scaleSlider = null;
		scaleField = null;
		resetButton = null;
		partModeButton = null;
		assemblyModeButton = null;
		scopeStatusLabel = null;
		snapSlider = null;
		snapField = null;
		snapDownButton = null;
		snapUpButton = null;
		snapReadoutLabel = null;
		minSizeField = null;
		maxSizeField = null;
		maxStepField = null;
		scalePartPropertiesToggle = null;
		scaleAttachedPartsToggle = null;
		disableVabAssemblySizeLimitToggle = null;
		hideVabEnvironmentToggle = null;
		extendFlightRenderDistanceToggle = null;
		advancedSettingsToggle = null;
		advancedSettingsContent = null;
		scaleSliderUserInput = false;
	}

	private static VisualElement BuildRoot()
	{
		VisualElement root = Element.Root("jk-scale-window", "jk-window", Array.Empty<VisualElement>());
		root.style.width = 520f;
		root.style.minWidth = 470f;
		root.style.maxWidth = 720f;
		root.style.height = Mathf.Clamp(Screen.height * 0.78f, 430f, 760f);
		root.style.minHeight = 260f;
		root.style.maxHeight = Mathf.Max(360f, Screen.height * 0.9f);
		root.style.overflow = Overflow.Hidden;
		root.style.paddingLeft = 11f;
		root.style.paddingRight = 11f;
		root.style.paddingTop = 9f;
		root.style.paddingBottom = 10f;
		root.style.flexDirection = FlexDirection.Column;

		root.Add(BuildHeader());
		contentScroll = new ScrollView(ScrollViewMode.Vertical) { name = "jk-content-scroll" };
		contentScroll.verticalScrollerVisibility = ScrollerVisibility.Auto;
		contentScroll.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
		contentScroll.style.flexBasis = 0f;
		contentScroll.style.flexGrow = 1f;
		contentScroll.style.flexShrink = 1f;
		contentScroll.style.minHeight = 0f;
		contentScroll.contentContainer.style.flexDirection = FlexDirection.Column;
		contentScroll.contentContainer.style.flexGrow = 0f;
		contentScroll.contentContainer.style.flexShrink = 0f;
		contentScroll.Add(BuildPartSection());
		contentScroll.Add(BuildScaleSection());
		contentScroll.Add(BuildSettingsSection());
		contentScroll.Add(BuildActions());
		contentScroll.Add(BuildMessage());
		root.Add(contentScroll);
		return root;
	}

	internal static void UpdateCursorTarget()
	{
		if (!IsVisible) return;
		SelectionPatch.UpdatePartUnderCursor();
	}

	internal static bool IsPointerOverWindow()
	{
		if (windowRoot?.panel == null) return false;
		Vector2 panelPosition = RuntimePanelUtils.ScreenToPanel(windowRoot.panel, Input.mousePosition);
		return windowRoot.worldBound.Contains(panelPosition);
	}

	private static VisualElement BuildHeader()
	{
		VisualElement header = new VisualElement { name = "jk-titlebar" };
		header.AddToClassList("jk-titlebar");
		header.AddToClassList("ui-sound-hover");
		header.style.flexDirection = FlexDirection.Row;
		header.style.alignItems = Align.Center;
		header.style.justifyContent = Justify.SpaceBetween;
		header.style.paddingBottom = 10f;
		header.style.marginBottom = 10f;
		header.style.borderBottomWidth = 1f;
		header.style.borderBottomColor = new Color(0.36f, 0.39f, 0.45f, 1f);

		VisualElement titles = new VisualElement();
		titles.style.flexDirection = FlexDirection.Column;
		Label title = MakeLabel("JUNKYARD SCALING", "jk-title");
		title.style.fontSize = 15f;
		title.style.unityFontStyleAndWeight = FontStyle.Bold;
		Label subtitle = MakeLabel("PART SIZE CONTROLS", "jk-subtitle");
		subtitle.style.fontSize = 9f;
		subtitle.style.marginTop = 2f;
		subtitle.style.color = new Color(0.66f, 0.70f, 0.77f, 1f);
		titles.Add(title);
		titles.Add(subtitle);
		header.Add(titles);
		Button closeButton = new Button(() =>
		{
			SetVisible(false);
			ScalePreview.Clear();
		})
		{
			text = "×",
			name = "jk-close-window"
		};
		AddButtonSounds(closeButton);
		closeButton.style.width = 28f;
		closeButton.style.height = 25f;
		closeButton.style.marginLeft = 8f;
		header.Add(closeButton);
		return header;
	}

	private static VisualElement BuildPartSection()
	{
		VisualElement section = MakeSection("jk-part-section");
		section.Add(MakeSectionLabel("SELECTED PART"));

		partNameLabel = MakeLabel("No part selected", "jk-part-name");
		partNameLabel.style.fontSize = 15f;
		partNameLabel.style.unityFontStyleAndWeight = FontStyle.Bold;
		partNameLabel.style.whiteSpace = WhiteSpace.Normal;
		partNameLabel.style.marginTop = 5f;
		section.Add(partNameLabel);

		partStatusLabel = MakeLabel("Choose a part in the VAB", "jk-part-status");
		partStatusLabel.style.fontSize = 11f;
		partStatusLabel.style.marginTop = 3f;
		partStatusLabel.style.color = new Color(0.67f, 0.70f, 0.76f, 1f);
		section.Add(partStatusLabel);

		VisualElement scope = new VisualElement();
		scope.style.marginTop = 10f;
		scope.Add(MakeSectionLabel("TARGET SCOPE"));
		VisualElement modeRow = new VisualElement();
		modeRow.style.flexDirection = FlexDirection.Row;
		modeRow.style.marginTop = 5f;
		partModeButton = new Button(() => ScalePreview.SetAssemblyMode(false)) { text = "Part", name = "jk-mode-part" };
		assemblyModeButton = new Button(() => ScalePreview.SetAssemblyMode(true)) { text = "Assembly", name = "jk-mode-assembly" };
		AddButtonSounds(partModeButton);
		AddButtonSounds(assemblyModeButton);
		partModeButton.style.flexGrow = 1f;
		assemblyModeButton.style.flexGrow = 1f;
		assemblyModeButton.style.marginLeft = 6f;
		partModeButton.AddToClassList("jk-mode-button");
		assemblyModeButton.AddToClassList("jk-mode-button");
		modeRow.Add(partModeButton);
		modeRow.Add(assemblyModeButton);
		scope.Add(modeRow);
		scopeStatusLabel = MakeLabel("Only the selected part", "jk-scope-status");
		scopeStatusLabel.style.fontSize = 10f;
		scopeStatusLabel.style.marginTop = 4f;
		scopeStatusLabel.style.color = new Color(0.67f, 0.70f, 0.76f, 1f);
		scope.Add(scopeStatusLabel);
		section.Add(scope);

		resourcesLabel = MakeLabel("Resources: —", "jk-resources");
		resourcesLabel.style.fontSize = 11f;
		resourcesLabel.style.marginTop = 8f;
		resourcesLabel.style.color = new Color(0.68f, 0.72f, 0.80f, 1f);
		section.Add(resourcesLabel);
		return section;
	}

	private static VisualElement BuildScaleSection()
	{
		VisualElement section = MakeSection("jk-scale-section");
		VisualElement heading = new VisualElement();
		heading.style.flexDirection = FlexDirection.Row;
		heading.style.alignItems = Align.Center;
		heading.style.justifyContent = Justify.SpaceBetween;
			heading.Add(MakeSectionLabel("SELECTED PART SIZE"));
			VisualElement currentReadout = new VisualElement();
			currentReadout.style.alignItems = Align.FlexEnd;
		scaleReadoutLabel = MakeLabel("— m", "jk-scale-readout");
		scaleReadoutLabel.style.fontSize = 21f;
		scaleReadoutLabel.style.unityFontStyleAndWeight = FontStyle.Bold;
		scaleReadoutLabel.style.color = new Color(0.84f, 0.86f, 0.91f, 1f);
		currentReadout.Add(scaleReadoutLabel);
		scaleFactorLabel = MakeLabel("—×", "jk-scale-factor-readout");
		scaleFactorLabel.style.fontSize = 11f;
		scaleFactorLabel.style.color = new Color(0.67f, 0.70f, 0.76f, 1f);
		currentReadout.Add(scaleFactorLabel);
		heading.Add(currentReadout);
		section.Add(heading);

		scaleSlider = new Slider(ScalingSettings.MinSizeMeters, ScalingSettings.MaxSizeMeters) { name = "jk-scale-slider" };
		scaleSlider.AddToClassList("jk-scale-slider");
		scaleSlider.AddToClassList("ui-sound-slider");
		scaleSlider.AddToClassList("ui-sound-hover");
		scaleSlider.style.marginTop = 10f;
		scaleSlider.style.marginBottom = 8f;
		scaleSlider.RegisterCallback<PointerDownEvent>(_ => scaleSliderUserInput = true, TrickleDown.TrickleDown);
		scaleSlider.RegisterCallback<PointerUpEvent>(_ => scaleSliderUserInput = false);
		scaleSlider.RegisterCallback<KeyDownEvent>(_ => scaleSliderUserInput = true, TrickleDown.TrickleDown);
		scaleSlider.RegisterCallback<KeyUpEvent>(_ => scaleSliderUserInput = false);
		scaleSlider.RegisterValueChangedCallback(evt =>
		{
			if (refreshing || !ScalePreview.HasSelectedPart) return;
			if (!scaleSliderUserInput)
			{
				ScalingLog.Debug("[Junkyard Scaling] Ignored stale size-slider event value=" + evt.newValue + " current=" + ScalePreview.CurrentSizeMeters);
				Refresh();
				return;
			}
			ScalePreview.SetSizeMeters(evt.newValue);
		});
		section.Add(scaleSlider);

		VisualElement valueRow = new VisualElement();
		valueRow.style.flexDirection = FlexDirection.Row;
		valueRow.style.alignItems = Align.Center;
		valueRow.style.justifyContent = Justify.SpaceBetween;
		valueRow.Add(MakeSettingLabel("Target size (m)"));
		scaleField = new TextField { name = "jk-scale-value" };
		AddButtonSounds(scaleField);
		scaleField.isDelayed = true;
		scaleField.tooltip = "Enter a target size in meters, or type MOAR to scale solid-fuel boosters to the configured maximum.";
		scaleField.style.width = 105f;
		scaleField.RegisterValueChangedCallback(evt => HandleScaleFieldInput(evt.newValue));
		valueRow.Add(scaleField);
		section.Add(valueRow);

		section.Add(BuildSizeStepControls());

		return section;
	}

	private static void HandleScaleFieldInput(string input)
	{
		if (refreshing || !ScalePreview.HasSelectedPart)
		{
			return;
		}
		string value = (input ?? string.Empty).Trim();
		if (string.Equals(value, "MOAR", StringComparison.OrdinalIgnoreCase))
		{
			(int Found, int Scaled) result = ScalePreview.ScaleSolidFuelBoostersToMaximum();
			if (result.Found == 0)
			{
				ReduxNotificationHelper.ShowPassive("Seriously?! NO SOLID ROCKET BOOSTERS?!?! HOW COULD YOU???");
			}
			else if (result.Scaled > 0)
			{
				ReduxNotificationHelper.ShowPassive("You want MOAR? Jeb's got you covered!");
			}
			else
			{
				ReduxNotificationHelper.ShowPassive("MOAR found solid-fuel boosters, but none could be scaled.");
			}
			return;
		}
		if (float.TryParse(value, out float meters) && !float.IsNaN(meters) && !float.IsInfinity(meters))
		{
			ScalePreview.SetSizeMeters(meters);
			return;
		}
		Refresh();
		if (messageLabel != null)
		{
			messageLabel.text = "Enter a size in meters or type MOAR.";
		}
	}

	private static VisualElement BuildSettingsSection()
	{
		VisualElement section = MakeSection("jk-settings-section");
		section.Add(MakeSectionLabel("PART PROPERTIES"));
		scalePartPropertiesToggle = BuildToggleRow(section, "jk-scale-part-properties", "Scale resources, mass, thrust, etc.", ScalingSettings.ScalePartProperties, ScalePreview.SetPartPropertiesEnabled);
		Label propertyNote = MakeLabel("Scales resources, mass/cost, engine performance, and supported part properties. Joint stress tolerance gets a 2× boost.", "jk-settings-note");
		propertyNote.style.fontSize = 10f;
		propertyNote.style.marginTop = 2f;
		propertyNote.style.whiteSpace = WhiteSpace.Normal;
		propertyNote.style.color = new Color(0.68f, 0.72f, 0.80f, 1f);
		section.Add(propertyNote);
		scaleAttachedPartsToggle = BuildToggleRow(section, "jk-scale-attached-parts", "Scale all attached parts", ScalingSettings.ScaleAttachedParts, ScalePreview.SetAttachedPartScaling);
		Label attachedPartsNote = MakeLabel("Scales the selected part and its attached descendants together.", "jk-settings-note");
		attachedPartsNote.style.fontSize = 10f;
		attachedPartsNote.style.marginTop = 2f;
		attachedPartsNote.style.whiteSpace = WhiteSpace.Normal;
		attachedPartsNote.style.color = new Color(0.68f, 0.72f, 0.80f, 1f);
		section.Add(attachedPartsNote);

		advancedSettingsToggle = BuildToggleRow(section, "jk-advanced-settings-toggle", "Advanced Settings", advancedSettingsOpen, SetAdvancedSettingsOpen);
		advancedSettingsContent = new VisualElement { name = "jk-advanced-settings-content" };
		advancedSettingsContent.style.flexDirection = FlexDirection.Column;
		advancedSettingsContent.style.marginTop = 5f;
		advancedSettingsContent.style.paddingLeft = 9f;
		advancedSettingsContent.style.borderLeftWidth = 1f;
		advancedSettingsContent.style.borderLeftColor = new Color(0.39f, 0.43f, 0.50f, 1f);
		advancedSettingsContent.style.display = advancedSettingsOpen ? DisplayStyle.Flex : DisplayStyle.None;
		advancedSettingsContent.Add(MakeSectionLabel("SIZE LIMITS"));
		minSizeField = AddSettingsField(advancedSettingsContent, "Minimum part size (m)", ScalingSettings.MinSizeMeters, SetMinimumSize);
		maxSizeField = AddSettingsField(advancedSettingsContent, "Maximum part size (m)", ScalingSettings.MaxSizeMeters, SetMaximumSize);
		maxStepField = AddSettingsField(advancedSettingsContent, "Maximum step (m)", ScalingSettings.MaxStepMeters, SetMaximumStep);
		Label note = MakeLabel("Hard size limits: 0.1 m to 25,000,000 m", "jk-settings-note");
		note.style.fontSize = 10f;
		note.style.marginTop = 4f;
		note.style.color = new Color(0.68f, 0.72f, 0.80f, 1f);
		advancedSettingsContent.Add(note);
		advancedSettingsContent.Add(MakeSectionLabel("BUILD LIMITS"));
		disableVabAssemblySizeLimitToggle = BuildToggleRow(advancedSettingsContent, "jk-disable-vab-assembly-size-limit", "Disable VAB assembly size limit", ScalingSettings.DisableVabAssemblySizeLimit, value => ScalingSettings.SetDisableVabAssemblySizeLimit(value));
		Label buildLimitNote = MakeLabel("Lets oversized assemblies exceed VAB build bounds. Part size limits still apply.", "jk-settings-note");
		buildLimitNote.style.fontSize = 10f;
		buildLimitNote.style.marginTop = 2f;
		buildLimitNote.style.whiteSpace = WhiteSpace.Normal;
		buildLimitNote.style.color = new Color(0.68f, 0.72f, 0.80f, 1f);
		advancedSettingsContent.Add(buildLimitNote);
		advancedSettingsContent.Add(MakeSectionLabel("VAB PERFORMANCE"));
		hideVabEnvironmentToggle = BuildToggleRow(advancedSettingsContent, "jk-hide-vab-environment", "Disable VAB environment rendering", ScalingSettings.HideVabEnvironment, value => ScalingSettings.SetHideVabEnvironment(value));
		Label environmentNote = MakeLabel("Hides the hangar scenery while keeping the VAB tools and build area active.", "jk-settings-note");
		environmentNote.style.fontSize = 10f;
		environmentNote.style.marginTop = 2f;
		environmentNote.style.whiteSpace = WhiteSpace.Normal;
		environmentNote.style.color = new Color(0.68f, 0.72f, 0.80f, 1f);
		advancedSettingsContent.Add(environmentNote);
		advancedSettingsContent.Add(MakeSectionLabel("FLIGHT RENDERING"));
		extendFlightRenderDistanceToggle = BuildToggleRow(advancedSettingsContent, "jk-extend-flight-render-distance", "Extend flight render distance (Experimental)", ScalingSettings.ExtendFlightRenderDistance, value => ScalingSettings.SetExtendFlightRenderDistance(value));
		Label renderDistanceNote = MakeLabel("Extends distant part rendering up to 50,000 km above atmospheres. May affect planetary atmosphere rendering.", "jk-settings-note");
		renderDistanceNote.style.fontSize = 10f;
		renderDistanceNote.style.marginTop = 2f;
		renderDistanceNote.style.whiteSpace = WhiteSpace.Normal;
		renderDistanceNote.style.color = new Color(0.68f, 0.72f, 0.80f, 1f);
		advancedSettingsContent.Add(renderDistanceNote);
		section.Add(advancedSettingsContent);
		return section;
	}

	private static Toggle BuildToggleRow(VisualElement parent, string name, string label, bool value, Action<bool> changed)
	{
		VisualElement row = new VisualElement { name = name + "-row" };
		row.style.flexDirection = FlexDirection.Row;
		row.style.alignItems = Align.Center;
		row.style.justifyContent = Justify.SpaceBetween;
		row.style.marginTop = 5f;
		row.Add(MakeSettingLabel(label));
		Toggle toggle = Element.Toggle(name, string.Empty, value, string.Empty, Array.Empty<VisualElement>());
		toggle.style.width = 54f;
		toggle.style.flexShrink = 0f;
		AddButtonSounds(toggle);
		toggle.RegisterValueChangedCallback(evt => changed(evt.newValue));
		row.Add(toggle);
		parent.Add(row);
		return toggle;
	}

	private static VisualElement MakeSettingLabel(string text)
	{
		VisualElement row = new VisualElement();
		row.style.flexDirection = FlexDirection.Row;
		row.style.alignItems = Align.Center;
		row.style.flexGrow = 1f;
		row.style.minWidth = 0f;
		row.style.marginRight = 8f;
		Label marker = MakeLabel("*", "jk-setting-marker");
		marker.style.fontSize = 15f;
		marker.style.unityFontStyleAndWeight = FontStyle.Bold;
		marker.style.color = new Color(0.42f, 0.35f, 0.94f, 1f);
		marker.style.marginRight = 3f;
		row.Add(marker);
		Label label = MakeLabel(text, "jk-setting-label");
		label.style.whiteSpace = WhiteSpace.Normal;
		row.Add(label);
		return row;
	}

	private static void SetAdvancedSettingsOpen(bool open)
	{
		advancedSettingsOpen = open;
		if (advancedSettingsContent != null)
		{
			advancedSettingsContent.style.display = open ? DisplayStyle.Flex : DisplayStyle.None;
		}
	}

	private static FloatField AddSettingsField(VisualElement section, string label, float value, Action<float> changed)
	{
		VisualElement row = new VisualElement();
		row.style.flexDirection = FlexDirection.Row;
		row.style.alignItems = Align.Center;
		row.style.justifyContent = Justify.SpaceBetween;
		row.style.marginTop = 5f;
		row.Add(MakeSettingLabel(label));
		FloatField field = new FloatField { value = value };
		field.isDelayed = true;
		field.style.width = 100f;
		AddButtonSounds(field);
		field.RegisterValueChangedCallback(evt => changed(evt.newValue));
		row.Add(field);
		section.Add(row);
		return field;
	}

	private static void SetMinimumSize(float value)
	{
		if (!ScalingSettings.SetMinSizeMeters(value))
		{
			Refresh();
			if (messageLabel != null) messageLabel.text = "Minimum must be at least 0.1 m and below the maximum size.";
		}
	}

	private static void SetMaximumSize(float value)
	{
		if (!ScalingSettings.SetMaxSizeMeters(value))
		{
			Refresh();
			if (messageLabel != null) messageLabel.text = "Maximum must be above the minimum size and no more than 25,000,000 m.";
		}
	}

	private static void SetMaximumStep(float value)
	{
		if (!ScalingSettings.SetMaxStepMeters(value))
		{
			Refresh();
			if (messageLabel != null) messageLabel.text = "Maximum step must be between 0.01 m and 10,000 m.";
		}
		else
		{
			SetSnapMeters(snapMeters);
		}
	}

	private static VisualElement BuildSizeStepControls()
	{
		VisualElement container = new VisualElement();
		container.style.marginTop = 12f;
		container.Add(MakeSectionLabel("SIZE STEP"));

		VisualElement stepRow = new VisualElement();
		stepRow.style.flexDirection = FlexDirection.Row;
		stepRow.style.alignItems = Align.Center;
		stepRow.style.marginTop = 5f;
		snapDownButton = new Button(() => ScalePreview.AdjustScaleByMeters(-snapMeters))
		{
			text = "− 0.10 m",
			name = "jk-size-step-down"
		};
		AddButtonSounds(snapDownButton);
		snapDownButton.style.flexGrow = 1f;
		snapUpButton = new Button(() => ScalePreview.AdjustScaleByMeters(snapMeters))
		{
			text = "+ 0.10 m",
			name = "jk-size-step-up"
		};
		AddButtonSounds(snapUpButton);
		snapUpButton.style.flexGrow = 1f;
		snapUpButton.style.marginLeft = 6f;
		stepRow.Add(snapDownButton);
		stepRow.Add(snapUpButton);
		container.Add(stepRow);

		snapSlider = new Slider(ScalingSettings.MinStepMeters, ScalingSettings.MaxStepMeters) { name = "jk-size-step-slider" };
		snapSlider.AddToClassList("jk-scale-slider");
		snapSlider.AddToClassList("ui-sound-slider");
		snapSlider.AddToClassList("ui-sound-hover");
		snapSlider.style.marginTop = 5f;
		snapSlider.RegisterValueChangedCallback(evt => SetSnapMeters(evt.newValue));
		container.Add(snapSlider);

		VisualElement preciseRow = new VisualElement();
		preciseRow.style.flexDirection = FlexDirection.Row;
		preciseRow.style.alignItems = Align.Center;
		preciseRow.style.justifyContent = Justify.SpaceBetween;
		preciseRow.style.marginTop = 2f;
		preciseRow.Add(MakeSettingLabel("Step size (m)"));
		snapField = new FloatField { name = "jk-size-step-value" };
		AddButtonSounds(snapField);
		snapField.isDelayed = true;
		snapField.style.width = 105f;
		snapField.RegisterValueChangedCallback(evt => SetSnapMeters(evt.newValue));
		preciseRow.Add(snapField);
		container.Add(preciseRow);

		snapReadoutLabel = MakeLabel("Changes selected part's longest dimension", "jk-size-step-readout");
		snapReadoutLabel.style.fontSize = 10f;
		snapReadoutLabel.style.marginTop = 3f;
		snapReadoutLabel.style.color = new Color(0.67f, 0.70f, 0.76f, 1f);
		container.Add(snapReadoutLabel);
		SetSnapMeters(snapMeters);
		return container;
	}

	private static void SetSnapMeters(float value)
	{
		if (float.IsNaN(value) || float.IsInfinity(value))
		{
			return;
		}
		snapMeters = Mathf.Clamp(value, ScalingSettings.MinStepMeters, ScalingSettings.MaxStepMeters);
		if (snapSlider != null)
		{
			snapSlider.highValue = ScalingSettings.MaxStepMeters;
		}
		snapSlider?.SetValueWithoutNotify(snapMeters);
		snapField?.SetValueWithoutNotify(snapMeters);
		if (snapDownButton != null)
		{
			snapDownButton.text = "− " + snapMeters.ToString("0.00") + " m";
		}
		if (snapUpButton != null)
		{
			snapUpButton.text = "+ " + snapMeters.ToString("0.00") + " m";
		}
		if (snapReadoutLabel != null)
		{
			snapReadoutLabel.text = "Each click changes longest dimension by " + snapMeters.ToString("0.00") + " m";
		}
	}

	private static VisualElement BuildActions()
	{
		VisualElement row = new VisualElement();
		row.AddToClassList("jk-actions");
		row.style.flexDirection = FlexDirection.Row;
		row.style.justifyContent = Justify.FlexEnd;
		row.style.flexShrink = 0f;
		row.style.marginTop = 10f;
		resetButton = new Button(ScalePreview.ResetScale) { text = "Reset to original size", name = "jk-reset" };
		resetButton.AddToClassList("jk-reset-button");
		AddButtonSounds(resetButton);
		resetButton.style.minWidth = 120f;
		row.Add(resetButton);
		return row;
	}

	private static VisualElement BuildMessage()
	{
		messageLabel = MakeLabel(string.Empty, "jk-message");
		messageLabel.style.flexShrink = 0f;
		messageLabel.style.whiteSpace = WhiteSpace.Normal;
		messageLabel.style.marginTop = 9f;
		messageLabel.style.color = new Color(1f, 0.69f, 0.42f, 1f);
		return messageLabel;
	}

	private static VisualElement MakeSection(string name)
	{
		VisualElement section = new VisualElement { name = name };
		section.AddToClassList("jk-section");
		section.style.flexShrink = 0f;
		section.style.paddingLeft = 7f;
		section.style.paddingRight = 7f;
		section.style.paddingTop = 8f;
		section.style.paddingBottom = 9f;
		section.style.marginTop = 0f;
		section.style.borderBottomWidth = 1f;
		section.style.borderBottomColor = new Color(0.30f, 0.33f, 0.39f, 1f);
		return section;
	}

	private static Label MakeSectionLabel(string text)
	{
		Label label = MakeLabel(text, "jk-section-heading");
		label.style.fontSize = 11f;
		label.style.unityFontStyleAndWeight = FontStyle.Bold;
		label.style.color = new Color(0.69f, 0.72f, 0.78f, 1f);
		return label;
	}

	private static Label MakeLabel(string text, string className)
	{
		Label label = new Label(text);
		label.AddToClassList(className);
		label.style.color = new Color(0.81f, 0.83f, 0.88f, 1f);
		return label;
	}

	private static void AddButtonSounds(VisualElement element)
	{
		element.AddToClassList("ui-sound-button");
		element.AddToClassList("ui-sound-hover");
	}

	private static void Refresh()
	{
		if (refreshing) return;
		refreshing = true;
		try
		{
			RefreshContents();
		}
		finally
		{
			refreshing = false;
		}
	}

	private static void RefreshContents()
	{
		bool hasPart = ScalePreview.HasSelectedPart;
		if (partNameLabel != null)
		{
			partNameLabel.text = ScalePreview.PartName;
		}
		if (partStatusLabel != null)
		{
			partStatusLabel.text = hasPart ? "Ready to resize" : "Right-click a part in the VAB to select it";
		}
		if (scopeStatusLabel != null)
		{
			scopeStatusLabel.text = ScalePreview.AssemblyMode
				? ScalePreview.TargetPartCount + " parts scale together; each observes the size limits"
				: !hasPart ? "Select a part to set its scaling scope"
				: ScalingSettings.ScaleAttachedParts
					? ScalePreview.TargetPartCount + " parts in the selected attachment branch"
					: "Only the selected part";
		}
		UpdateModeButtonStyles();
		if (scaleReadoutLabel != null)
		{
			scaleReadoutLabel.text = hasPart ? ScalePreview.CurrentSizeMeters.ToString("0.00") + " m" : "— m";
		}
		if (scaleFactorLabel != null)
		{
			scaleFactorLabel.text = hasPart ? ScalePreview.CurrentScale.ToString("0.00") + "× scale" : "—× scale";
		}
		if (resourcesLabel != null)
		{
			resourcesLabel.text = hasPart ? "Resource types scaled: " + ScalePreview.ResourceCount : "Resources: —";
		}
		if (messageLabel != null)
		{
			messageLabel.text = ScalePreview.Message ?? string.Empty;
		}
		if (scaleSlider != null)
		{
			float low = hasPart ? ScalePreview.MinSizeMeters : ScalingSettings.MinSizeMeters;
			float high = hasPart ? ScalePreview.MaxSizeMeters : ScalingSettings.MaxSizeMeters;
			if (high <= low) high = low + 0.001f;
			if (!Mathf.Approximately(scaleSlider.lowValue, low) || !Mathf.Approximately(scaleSlider.highValue, high))
			{
				scaleSlider.lowValue = Mathf.Min(scaleSlider.lowValue, low);
				scaleSlider.highValue = Mathf.Max(scaleSlider.highValue, high);
				scaleSlider.lowValue = low;
				scaleSlider.highValue = high;
			}
			float sliderValue = hasPart ? Mathf.Clamp(ScalePreview.CurrentSizeMeters, low, high) : low;
			if (!Mathf.Approximately(scaleSlider.value, sliderValue))
			{
				scaleSlider.SetValueWithoutNotify(sliderValue);
			}
			scaleSlider.SetEnabled(hasPart);
		}
		if (scaleField != null)
		{
			scaleField.SetValueWithoutNotify((hasPart ? ScalePreview.CurrentSizeMeters : ScalingSettings.MinSizeMeters).ToString("0.00"));
			scaleField.SetEnabled(hasPart);
		}
		minSizeField?.SetValueWithoutNotify(ScalingSettings.MinSizeMeters);
		maxSizeField?.SetValueWithoutNotify(ScalingSettings.MaxSizeMeters);
		maxStepField?.SetValueWithoutNotify(ScalingSettings.MaxStepMeters);
		scalePartPropertiesToggle?.SetValueWithoutNotify(ScalingSettings.ScalePartProperties);
		scaleAttachedPartsToggle?.SetValueWithoutNotify(ScalingSettings.ScaleAttachedParts);
		disableVabAssemblySizeLimitToggle?.SetValueWithoutNotify(ScalingSettings.DisableVabAssemblySizeLimit);
		hideVabEnvironmentToggle?.SetValueWithoutNotify(ScalingSettings.HideVabEnvironment);
		extendFlightRenderDistanceToggle?.SetValueWithoutNotify(ScalingSettings.ExtendFlightRenderDistance);
		advancedSettingsToggle?.SetValueWithoutNotify(advancedSettingsOpen);
		if (advancedSettingsContent != null)
		{
			advancedSettingsContent.style.display = advancedSettingsOpen ? DisplayStyle.Flex : DisplayStyle.None;
		}
		SetSnapMeters(snapMeters);
		if (resetButton != null)
		{
			resetButton.SetEnabled(hasPart);
		}
		snapDownButton?.SetEnabled(hasPart);
		snapUpButton?.SetEnabled(hasPart);
	}

	private static void UpdateModeButtonStyles()
	{
		Color active = new Color(0.31f, 0.29f, 0.84f, 1f);
		Color inactive = new Color(0.17f, 0.19f, 0.23f, 1f);
		Color activeText = new Color(0.96f, 0.97f, 1f, 1f);
		Color inactiveText = new Color(0.76f, 0.78f, 0.83f, 1f);
		if (partModeButton != null)
		{
			partModeButton.style.backgroundColor = ScalePreview.AssemblyMode ? inactive : active;
			partModeButton.style.color = ScalePreview.AssemblyMode ? inactiveText : activeText;
			SetModeButtonBorder(partModeButton, !ScalePreview.AssemblyMode);
		}
		if (assemblyModeButton != null)
		{
			assemblyModeButton.style.backgroundColor = ScalePreview.AssemblyMode ? active : inactive;
			assemblyModeButton.style.color = ScalePreview.AssemblyMode ? activeText : inactiveText;
			SetModeButtonBorder(assemblyModeButton, ScalePreview.AssemblyMode);
		}
	}

	private static void SetModeButtonBorder(Button button, bool active)
	{
		Color border = active
			? new Color(0.61f, 0.59f, 0.98f, 1f)
			: new Color(0.49f, 0.52f, 0.59f, 1f);
		button.style.borderTopWidth = 1f;
		button.style.borderBottomWidth = 1f;
		button.style.borderLeftWidth = 1f;
		button.style.borderRightWidth = 1f;
		button.style.borderTopColor = border;
		button.style.borderBottomColor = border;
		button.style.borderLeftColor = border;
		button.style.borderRightColor = border;
	}
}

