// Hold Short - Go Around Mod for Cities:Skylines
// Concept and verification by MistrMcD 2026
// Coding by MisterMcD, Gemini & CoPilot

using ColossalFramework;
using ColossalFramework.IO;
using ColossalFramework.Math;
using ColossalFramework.UI;
using HarmonyLib;
using ICities;
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using System.Xml.Serialization;
using UnityEngine;

namespace HoldShort
{
    public enum GoAroundPatternType
    {
        LeftHand,
        RightHand
    }

    public enum AircraftOriginKind
    {
        Ignored,
        Dlc,
        Vanilla
    }

    // ==========================================
    // 1. MOD CONFIGURATION & LIVE OPTIONS UI
    // ==========================================
    public class ModEntry : IUserMod
    {
        public const string ModVersion = "1.00p";

        public string Name => "Hold Short";
        public string Description => "Air Traffic Control for DLC and regular airports.";

        private static int GoAroundPatternToDropdownIndex(GoAroundPatternType pattern)
        {
            return pattern == GoAroundPatternType.RightHand ? 1 : 0;
        }

        private static GoAroundPatternType DropdownIndexToGoAroundPattern(int index)
        {
            return index == 1 ? GoAroundPatternType.RightHand : GoAroundPatternType.LeftHand;
        }

        private static void ConfigureSliderWidthAndLabel(UISlider slider, UILabel label, string tooltipText)
        {
            if (slider == null) return;
            slider.tooltip = tooltipText;

            float baseWidth = slider.width > 1f ? slider.width : 260f;
            float expandedWidth = baseWidth * 1.5f;
            slider.width = expandedWidth;

            if (slider.parent != null)
            {
                if (slider.parent.width < expandedWidth + 36f)
                {
                    slider.parent.width = expandedWidth + 36f;
                }
                if (label == null)
                {
                    label = slider.parent.Find<UILabel>("Label");
                }
            }

            if (label != null)
            {
                label.tooltip = tooltipText;
                label.wordWrap = false;
                label.autoSize = true;
                label.textAlignment = UIHorizontalAlignment.Left;
                label.padding = new RectOffset(0, 12, 0, 2);
                label.relativePosition = new Vector3(0f, label.relativePosition.y);
                slider.relativePosition = new Vector3(
                    slider.relativePosition.x,
                    Mathf.Max(slider.relativePosition.y, label.relativePosition.y + label.height + 6f)
                );
            }
        }

        public void OnSettingsUI(UIHelperBase helper)
        {
            HoldShortConfig.Load();
            HoldShortConfig cfg = HoldShortConfig.Instance;
            UIHelperBase group = helper.AddGroup("Hold Short Settings");

            UICheckBox enableModCb = null;
            UICheckBox taxiHoldCb = null;
            UICheckBox reservationCb = null;
            UICheckBox goAroundCb = null;
            UICheckBox vanillaGoAroundCb = null;
            UICheckBox debugCheckbox = null;

            UIDropDown patternDropdown = null;
            UILabel patternLabel = null;
            UISlider goAroundDistSlider = null;
            UILabel gaDistLabel = null;
            UISlider patternWidthSlider = null;
            UILabel pwLabel = null;
            UISlider maxGoAroundSlider = null;
            UILabel maxGaLabel = null;
            UISlider vanillaRangeSlider = null;
            UILabel vanillaRangeLabel = null;
            UISlider holdShortSlider = null;
            UILabel hsLabel = null;
            UISlider offsetSlider = null;
            UILabel offLabel = null;

            GoAroundPatternType selectedPattern = cfg.GoAroundPattern;
            bool isSyncingPatternUi = false;

            void SyncUiState()
            {
                SyncGoAroundHierarchy(
                    goAroundCb,
                    holdShortSlider,
                    hsLabel,
                    offsetSlider,
                    offLabel,
                    patternDropdown,
                    patternLabel,
                    goAroundDistSlider,
                    gaDistLabel,
                    patternWidthSlider,
                    pwLabel,
                    maxGoAroundSlider,
                    maxGaLabel,
                    vanillaRangeSlider,
                    vanillaRangeLabel,
                    ref selectedPattern,
                    ref isSyncingPatternUi);
            }

            enableModCb = (UICheckBox)group.AddCheckbox("Enable Mod", cfg.EnableMod, (b) => {
                HoldShortConfig.Instance.EnableMod = b;
                HoldShortManager.ResetAllModState(b);
            });
            if (enableModCb != null)
            {
                enableModCb.tooltip = "Turns the entire Hold Short mod on or off and resets all mod state for a fresh start.";
            }

            taxiHoldCb = (UICheckBox)group.AddCheckbox("Enable Hold Short Detection at DLC Airports", cfg.EnableTaxiwayCrossingHold, (b) => {
                HoldShortConfig.Instance.EnableTaxiwayCrossingHold = b;
                if (!b)
                {
                    HoldShortPatch.ClearMarkerHoldsOnly();
                }
                SyncUiState();
            });
            if (taxiHoldCb != null)
            {
                taxiHoldCb.tooltip = "Makes taxiing planes claim a hold-short crossing reservation to cross a runway.";
            }

            reservationCb = (UICheckBox)group.AddCheckbox("Enable Runway Reservations at DLC Airports", cfg.EnableRunwayReservations, (b) => {
                HoldShortConfig.Instance.EnableRunwayReservations = b;
                SyncUiState();
            });
            if (reservationCb != null)
            {
                reservationCb.tooltip = "Locks a runway and its crossing runways for a plane taking off or landing.";
            }

            goAroundCb = (UICheckBox)group.AddCheckbox(
                "Enable Go Arounds at DLC Airports",
                cfg.EnableGoArounds,
                (b) => {
                    HoldShortConfig.Instance.EnableGoArounds = b;
                    SyncUiState();
                }
            );
            if (goAroundCb != null)
            {
                goAroundCb.tooltip = "Sends landing planes into a go-around pattern if the target or crossing runway is unavailable.";
            }

            vanillaGoAroundCb = (UICheckBox)group.AddCheckbox(
                "Enable Go Arounds at regular airports",
                cfg.EnableVanillaGoArounds,
                (b) => {
                    HoldShortConfig.Instance.EnableVanillaGoArounds = b;
                    SyncUiState();
                }
            );
            if (vanillaGoAroundCb != null)
            {
                vanillaGoAroundCb.tooltip = "Enables runway conflict detection go-arounds at non-DLC airports.";
            }

            group.AddSpace(14);

            string[] patternItems = new string[] { "Left", "Right" };
            patternDropdown = (UIDropDown)group.AddDropdown(
                "Go Around Pattern",
                patternItems,
                GoAroundPatternToDropdownIndex(selectedPattern),
                (selIdx) => {
                    if (isSyncingPatternUi) return;
                    selectedPattern = DropdownIndexToGoAroundPattern(selIdx);
                    HoldShortConfig.Instance.GoAroundPattern = selectedPattern;
                }
            );
            if (patternDropdown != null)
            {
                patternDropdown.tooltip = "Select Left or Right go-around pattern.";
                if (patternDropdown.parent != null)
                {
                    patternLabel = patternDropdown.parent.Find<UILabel>("Label");
                    if (patternLabel != null) patternLabel.tooltip = patternDropdown.tooltip;
                }
            }

            group.AddSpace(12);

            float initClimbout = Mathf.Clamp(cfg.GoAroundClimboutDistance, 500f, 1500f);
            goAroundDistSlider = (UISlider)group.AddSlider(
                string.Format("Go Around Climbout Distance: {0}m", Mathf.RoundToInt(initClimbout)),
                500f, 1500f, 10f, initClimbout, (val) => {
                    HoldShortConfig.Instance.GoAroundClimboutDistance = Mathf.Clamp(val, 500f, 1500f);
                }
            );
            if (goAroundDistSlider != null)
            {
                if (goAroundDistSlider.parent != null) gaDistLabel = goAroundDistSlider.parent.Find<UILabel>("Label");
                ConfigureSliderWidthAndLabel(
                    goAroundDistSlider,
                    gaDistLabel,
                    "Distance along runway heading in a 12-degree climb before starting downwind turn."
                );
                if (gaDistLabel != null)
                {
                    goAroundDistSlider.eventValueChanged += (component, value) => {
                        gaDistLabel.text = string.Format("Go Around Climbout Distance: {0}m", Mathf.RoundToInt(value));
                    };
                }
            }

            group.AddSpace(12);

            float initPatternWidth = Mathf.Clamp(cfg.GoAroundPatternWidth, 250f, 750f);
            patternWidthSlider = (UISlider)group.AddSlider(
                string.Format("Go Around Pattern Width: {0}m", Mathf.RoundToInt(initPatternWidth)),
                250f, 750f, 1f, initPatternWidth, (val) => {
                    HoldShortConfig.Instance.GoAroundPatternWidth = Mathf.Clamp(val, 250f, 750f);
                }
            );
            if (patternWidthSlider != null)
            {
                if (patternWidthSlider.parent != null) pwLabel = patternWidthSlider.parent.Find<UILabel>("Label");
                ConfigureSliderWidthAndLabel(
                    patternWidthSlider,
                    pwLabel,
                    "Downwind turn width (+/- 15% variance applied per go-around)."
                );
                if (pwLabel != null)
                {
                    patternWidthSlider.eventValueChanged += (component, value) => {
                        pwLabel.text = string.Format("Go Around Pattern Width: {0}m", Mathf.RoundToInt(value));
                    };
                }
            }

            group.AddSpace(12);

            maxGoAroundSlider = (UISlider)group.AddSlider(
                string.Format("Go Around Maximum Attempts: {0}", cfg.MaxGoAroundAttempts),
                1f, 5f, 1f, cfg.MaxGoAroundAttempts, (val) => {
                    HoldShortConfig.Instance.MaxGoAroundAttempts = Mathf.Clamp(Mathf.RoundToInt(val), 1, 5);
                }
            );
            if (maxGoAroundSlider != null)
            {
                if (maxGoAroundSlider.parent != null) maxGaLabel = maxGoAroundSlider.parent.Find<UILabel>("Label");
                ConfigureSliderWidthAndLabel(
                    maxGoAroundSlider,
                    maxGaLabel,
                    "Maximum go-arounds before release to standard Game AI."
                );
                if (maxGaLabel != null)
                {
                    maxGoAroundSlider.eventValueChanged += (component, value) => {
                        maxGaLabel.text = string.Format("Go Around Maximum Attempts: {0}", Mathf.RoundToInt(value));
                    };
                }
            }

            group.AddSpace(12);

            vanillaRangeSlider = (UISlider)group.AddSlider(
                string.Format("Go Around Detection Range: {0}m", Mathf.RoundToInt(cfg.VanillaGoAroundDetectionRange)),
                200f, 1200f, 10f, cfg.VanillaGoAroundDetectionRange, (val) => {
                    HoldShortConfig.Instance.VanillaGoAroundDetectionRange = Mathf.Clamp(val, 200f, 1200f);
                }
            );
            if (vanillaRangeSlider != null)
            {
                if (vanillaRangeSlider.parent != null) vanillaRangeLabel = vanillaRangeSlider.parent.Find<UILabel>("Label");
                ConfigureSliderWidthAndLabel(
                    vanillaRangeSlider,
                    vanillaRangeLabel,
                    "Forward detection range for conflicting aircraft."
                );
                if (vanillaRangeLabel != null)
                {
                    vanillaRangeLabel.text = string.Format("Go Around Detection Range: {0}m", Mathf.RoundToInt(cfg.VanillaGoAroundDetectionRange));
                    vanillaRangeSlider.eventValueChanged += (component, value) => {
                        vanillaRangeLabel.text = string.Format("Go Around Detection Range: {0}m", Mathf.RoundToInt(value));
                    };
                }
            }

            group.AddSpace(12);

            holdShortSlider = (UISlider)group.AddSlider(
                string.Format("Hold-Short Trigger Distance: {0}m", Mathf.RoundToInt(cfg.HoldShortDistance)),
                20f, 96f, 1f, cfg.HoldShortDistance, (val) => {
                    HoldShortConfig.Instance.HoldShortDistance = val;
                }
            );
            if (holdShortSlider != null)
            {
                if (holdShortSlider.parent != null) hsLabel = holdShortSlider.parent.Find<UILabel>("Label");
                ConfigureSliderWidthAndLabel(
                    holdShortSlider,
                    hsLabel,
                    "Hold Short trigger distance from marker to request clearance to cross."
                );
                if (hsLabel != null)
                {
                    holdShortSlider.eventValueChanged += (component, value) => {
                        hsLabel.text = string.Format("Hold-Short Trigger Distance: {0}m", Mathf.RoundToInt(value));
                    };
                }
            }

            group.AddSpace(12);

            offsetSlider = (UISlider)group.AddSlider(
                string.Format("Hold Short Stop Offset: {0}m", Mathf.RoundToInt(cfg.HoldShortStopOffset)),
                5f, 48f, 1f, cfg.HoldShortStopOffset, (val) => {
                    HoldShortConfig.Instance.HoldShortStopOffset = val;
                }
            );
            if (offsetSlider != null)
            {
                if (offsetSlider.parent != null) offLabel = offsetSlider.parent.Find<UILabel>("Label");
                ConfigureSliderWidthAndLabel(
                    offsetSlider,
                    offLabel,
                    "Stopping offset before a hold-short marker so a plane stops before the marker."
                );
                if (offLabel != null)
                {
                    offsetSlider.eventValueChanged += (component, value) => {
                        offLabel.text = string.Format("Hold Short Stop Offset: {0}m", Mathf.RoundToInt(value));
                    };
                }
            }

            SyncUiState();

            group.AddSpace(24);

            debugCheckbox = (UICheckBox)group.AddCheckbox("Enable Live Debug Logging", cfg.EnableDebugLogging, (b) => {
                HoldShortConfig c = HoldShortConfig.Instance;
                bool wasDisabled = !c.EnableDebugLogging;
                c.EnableDebugLogging = b;

                if (b && wasDisabled)
                {
                    Debug.Log("[HoldShort] (" + ModVersion + ") Live debug logging enabled. Reprinting airport map...");
                    HoldShortManager.PrintMappedIntersections();
                }
            });
            if (debugCheckbox != null)
            {
                debugCheckbox.tooltip = "Writes airport map, runway reservations, crossing hold-short reservations, and go-around transitions to the game log.";
            }

            group.AddSpace(16);

            UIButton resetBtn = (UIButton)group.AddButton("Reset Defaults", () => {
                HoldShortConfig.Instance = new HoldShortConfig();
                HoldShortConfig c = HoldShortConfig.Instance;
                selectedPattern = GoAroundPatternType.LeftHand;

                if (enableModCb != null) enableModCb.isChecked = true;
                if (taxiHoldCb != null) taxiHoldCb.isChecked = true;
                if (reservationCb != null) reservationCb.isChecked = true;
                if (goAroundCb != null) goAroundCb.isChecked = true;
                if (vanillaGoAroundCb != null) vanillaGoAroundCb.isChecked = true;
                if (debugCheckbox != null) debugCheckbox.isChecked = false;
                SyncUiState();
                if (holdShortSlider != null) holdShortSlider.value = 48f;
                if (offsetSlider != null) offsetSlider.value = 24f;
                if (goAroundDistSlider != null) goAroundDistSlider.value = 1000f;
                if (patternWidthSlider != null) patternWidthSlider.value = 350f;
                if (maxGoAroundSlider != null) maxGoAroundSlider.value = 3f;
                if (vanillaRangeSlider != null) vanillaRangeSlider.value = 600f;
                if (hsLabel != null) hsLabel.text = "Hold-Short Trigger Distance: 48m";
                if (offLabel != null) offLabel.text = "Hold Short Stop Offset: 24m";
                if (gaDistLabel != null) gaDistLabel.text = "Go Around Climbout Distance: 1000m";
                if (pwLabel != null) pwLabel.text = "Go Around Pattern Width: 350m";
                if (maxGaLabel != null) maxGaLabel.text = "Go Around Maximum Attempts: 3";
                if (vanillaRangeLabel != null) vanillaRangeLabel.text = "Go Around Detection Range: 600m";

                HoldShortConfig.Save();
                HoldShortManager.ResetAllModState(true);
                Debug.Log("[HoldShort] (" + ModVersion + ") Settings reset to defaults, state cleared, and saved.");
            });
            if (resetBtn != null)
            {
                resetBtn.tooltip = "Restores all settings back to their recommended default values and saves them.";
            }

            group.AddSpace(8);

            UIButton saveBtn = (UIButton)group.AddButton("Save", () => {
                HoldShortConfig c = HoldShortConfig.Instance;
                c.GoAroundPattern = selectedPattern;
                HoldShortConfig.Save();
                Debug.Log("[HoldShort] (" + ModVersion + ") Saved HoldShortConfig.xml.");
            });
            if (saveBtn != null)
            {
                saveBtn.tooltip = "Saves your current slider and checkbox settings so they are remembered next time you play.";
            }
        }

        private static void ApplyControlEnabledState(UIComponent control, UILabel label, bool enabled)
        {
            if (control != null)
            {
                control.isEnabled = enabled;
                control.opacity = enabled ? 1.0f : 0.48f;
            }
            if (label != null)
            {
                label.textColor = enabled
                    ? new Color32(255, 255, 255, 255)
                    : new Color32(140, 145, 150, 255);
            }
        }

        private static void SyncGoAroundHierarchy(
            UICheckBox goAroundCb,
            UISlider holdShortSlider,
            UILabel hsLabel,
            UISlider offsetSlider,
            UILabel offLabel,
            UIDropDown patternDropdown,
            UILabel patternLabel,
            UISlider goAroundDistSlider,
            UILabel gaDistLabel,
            UISlider patternWidthSlider,
            UILabel pwLabel,
            UISlider maxGoAroundSlider,
            UILabel maxGaLabel,
            UISlider vanillaRangeSlider,
            UILabel vanillaRangeLabel,
            ref GoAroundPatternType selectedPattern,
            ref bool isSyncingPatternUi)
        {
            HoldShortConfig cfg = HoldShortConfig.Instance;
            bool reservationsEnabled = cfg.EnableRunwayReservations;

            ApplyControlEnabledState(goAroundCb, goAroundCb?.label, reservationsEnabled);
            ApplyControlEnabledState(holdShortSlider, hsLabel, true);
            ApplyControlEnabledState(offsetSlider, offLabel, true);

            isSyncingPatternUi = true;
            try
            {
                int targetIdx = GoAroundPatternToDropdownIndex(selectedPattern);
                if (patternDropdown != null && patternDropdown.selectedIndex != targetIdx)
                {
                    patternDropdown.selectedIndex = targetIdx;
                }
                ApplyControlEnabledState(patternDropdown, patternLabel, true);
                ApplyControlEnabledState(goAroundDistSlider, gaDistLabel, true);
                ApplyControlEnabledState(patternWidthSlider, pwLabel, true);
                ApplyControlEnabledState(maxGoAroundSlider, maxGaLabel, true);
                ApplyControlEnabledState(vanillaRangeSlider, vanillaRangeLabel, true);
            }
            finally
            {
                isSyncingPatternUi = false;
            }
        }
    }

    [XmlRoot("HoldShortConfig")]
    public class HoldShortConfig
    {
        private static readonly string ConfigPath = Path.Combine(DataLocation.localApplicationData, "HoldShortConfig.xml");
        public static HoldShortConfig Instance = new HoldShortConfig();

        public bool EnableMod = true;
        public bool EnableTaxiwayCrossingHold = true;
        public bool EnableRunwayReservations = true;
        public bool EnableGoArounds = true;
        public bool EnableVanillaGoArounds = true;
        public GoAroundPatternType GoAroundPattern = GoAroundPatternType.LeftHand;
        public bool EnableDebugLogging = false;
        public float HoldShortDistance = 48f;
        public float HoldShortStopOffset = 24f;
        public float GoAroundClimboutDistance = 1000f;
        public float GoAroundPatternWidth = 350f;
        public int MaxGoAroundAttempts = 3;
        public float VanillaGoAroundDetectionRange = 600f;
        public float MaxTaxiSpeed = 18.0f;
        public float StopAnchorSpeedThreshold = 0.20f;
        public float SmoothDecelBase = 1.8f;
        public float SmoothDecelLinear = 0.20f;
        public float MaxTakeoffReservationHoldSeconds = 60.0f;
        public float PerVehicleHoldAuditIntervalSeconds = 1.0f;
        public float MaxStuckHoldSeconds = 60.0f;
        public float LandedGateStopSeconds = 30.0f;
        public float RunwayCenterlineHalfWidth = 28.0f;
        public float IntersectionPassRadiusMeters = 14.0f;
        public float MinRunwayTravelAlignmentDot = 0.55f;
        public float FinalMarkerPassBufferMeters = 28.0f;
        public float CrossingCompletionClearDistance = 36.0f;
        public float VanillaCorridorHalfWidth = 14.0f;
        public float VanillaSameOrLowerAltitudeMargin = 1.5f;
        public float VanillaExitWaitElevationTolerance = 4.0f;
        public float VanillaMinCheckAgl = 5.0f;
        public float VanillaTriggerAglTarget = 80.0f;
        public float VanillaMaxCheckAgl = 105.0f;
        public float VanillaMapBoundaryLimit = 8200.0f;
        public float ClimbPitchDeg = 12.0f;
        public float GlideslopeAngleDeg = 15.0f;
        public float MinFinalApproachDistanceMeters = 2500.0f;
        public float PatternVarianceRatio = 0.15f;
        public float WaypointArrivalRadiusMeters = 140.0f;
        public float MaxGoAroundTotalDurationSeconds = 180.0f;

        public static float EffectiveHoldShortDistance => Instance.HoldShortDistance;
        public static float EffectiveHoldShortStopOffset => Instance.HoldShortStopOffset;
        public static bool EffectiveGoAroundsEnabled => Instance.EnableMod && Instance.EnableRunwayReservations && Instance.EnableGoArounds;
        public static bool EffectiveVanillaGoAroundsEnabled => Instance.EnableMod && Instance.EnableVanillaGoArounds;
        public static float EffectiveGoAroundClimboutDistance => Mathf.Clamp(Instance.GoAroundClimboutDistance, 500f, 1500f);
        public static float EffectiveGoAroundPatternWidth => Mathf.Clamp(Instance.GoAroundPatternWidth, 250f, 750f);
        public static int EffectiveMaxGoAroundAttempts => Mathf.Clamp(Instance.MaxGoAroundAttempts, 1, 5);
        public static float EffectiveVanillaGoAroundDetectionRange => Mathf.Clamp(Instance.VanillaGoAroundDetectionRange, 200f, 1200f);
        public static float EffectiveMaxTaxiSpeed => Mathf.Clamp(Instance.MaxTaxiSpeed, 1f, 100f);
        public static float EffectiveStopAnchorSpeedThreshold => Mathf.Clamp(Instance.StopAnchorSpeedThreshold, 0.01f, 5f);
        public static float EffectiveSmoothDecelBase => Mathf.Clamp(Instance.SmoothDecelBase, 0f, 20f);
        public static float EffectiveSmoothDecelLinear => Mathf.Clamp(Instance.SmoothDecelLinear, 0f, 2f);
        public static float EffectiveMaxTakeoffReservationHoldSeconds => Mathf.Clamp(Instance.MaxTakeoffReservationHoldSeconds, 5f, 600f);
        public static float EffectivePerVehicleHoldAuditIntervalSeconds => Mathf.Clamp(Instance.PerVehicleHoldAuditIntervalSeconds, 0.1f, 10f);
        public static float EffectiveMaxStuckHoldSeconds => Mathf.Clamp(Instance.MaxStuckHoldSeconds, 5f, 600f);
        public static float EffectiveLandedGateStopSeconds => Mathf.Clamp(Instance.LandedGateStopSeconds, 0f, 300f);
        public static float EffectiveRunwayCenterlineHalfWidth => Mathf.Clamp(Instance.RunwayCenterlineHalfWidth, 1f, 100f);
        public static float EffectiveIntersectionPassRadiusMeters => Mathf.Clamp(Instance.IntersectionPassRadiusMeters, 1f, 100f);
        public static float EffectiveMinRunwayTravelAlignmentDot => Mathf.Clamp(Instance.MinRunwayTravelAlignmentDot, -1f, 1f);
        public static float EffectiveFinalMarkerPassBufferMeters => Mathf.Clamp(Instance.FinalMarkerPassBufferMeters, 0f, 100f);
        public static float EffectiveCrossingCompletionClearDistance => Mathf.Clamp(Instance.CrossingCompletionClearDistance, 1f, 200f);
        public static float EffectiveVanillaCorridorHalfWidth => Mathf.Clamp(Instance.VanillaCorridorHalfWidth, 1f, 200f);
        public static float EffectiveVanillaSameOrLowerAltitudeMargin => Mathf.Clamp(Instance.VanillaSameOrLowerAltitudeMargin, 0f, 20f);
        public static float EffectiveVanillaExitWaitElevationTolerance => Mathf.Clamp(Instance.VanillaExitWaitElevationTolerance, 0f, 50f);
        public static float EffectiveVanillaMinCheckAgl => Mathf.Clamp(Instance.VanillaMinCheckAgl, 0f, 100f);
        public static float EffectiveVanillaTriggerAglTarget => Mathf.Clamp(Instance.VanillaTriggerAglTarget, 1f, 500f);
        public static float EffectiveVanillaMaxCheckAgl => Mathf.Clamp(Instance.VanillaMaxCheckAgl, 1f, 1000f);
        public static float EffectiveVanillaMapBoundaryLimit => Mathf.Clamp(Instance.VanillaMapBoundaryLimit, 1000f, 20000f);
        public static float EffectiveClimbPitchDeg => Mathf.Clamp(Instance.ClimbPitchDeg, 0f, 45f);
        public static float EffectiveGlideslopeAngleDeg => Mathf.Clamp(Instance.GlideslopeAngleDeg, 1f, 45f);
        public static float EffectiveMinFinalApproachDistanceMeters => Mathf.Clamp(Instance.MinFinalApproachDistanceMeters, 100f, 10000f);
        public static float EffectivePatternVarianceRatio => Mathf.Clamp(Instance.PatternVarianceRatio, 0f, 1f);
        public static float EffectiveWaypointArrivalRadiusMeters => Mathf.Clamp(Instance.WaypointArrivalRadiusMeters, 10f, 1000f);
        public static float EffectiveMaxGoAroundTotalDurationSeconds => Mathf.Clamp(Instance.MaxGoAroundTotalDurationSeconds, 10f, 600f);

        public static void Load()
        {
            try
            {
                if (File.Exists(ConfigPath))
                {
                    XmlSerializer serializer = new XmlSerializer(typeof(HoldShortConfig));
                    using (StreamReader reader = new StreamReader(ConfigPath))
                    {
                        Instance = (HoldShortConfig)serializer.Deserialize(reader);
                    }
                    Instance.HoldShortDistance = Mathf.Clamp(Instance.HoldShortDistance, 20f, 96f);
                    Instance.HoldShortStopOffset = Mathf.Clamp(Instance.HoldShortStopOffset, 5f, 48f);
                    Instance.GoAroundClimboutDistance = Mathf.Clamp(Instance.GoAroundClimboutDistance, 500f, 1500f);
                    Instance.GoAroundPatternWidth = Mathf.Clamp(Instance.GoAroundPatternWidth, 250f, 750f);
                    Instance.MaxGoAroundAttempts = Mathf.Clamp(Instance.MaxGoAroundAttempts, 1, 5);
                    Instance.VanillaGoAroundDetectionRange = Mathf.Clamp(Instance.VanillaGoAroundDetectionRange, 200f, 1200f);
                    ClampAdvancedValues();
                    if (!Enum.IsDefined(typeof(GoAroundPatternType), Instance.GoAroundPattern))
                    {
                        Instance.GoAroundPattern = GoAroundPatternType.LeftHand;
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[HoldShort] Could not load config: " + ex.Message);
            }
        }

        public static void Save()
        {
            try
            {
                Instance.GoAroundClimboutDistance = Mathf.Clamp(Instance.GoAroundClimboutDistance, 500f, 1500f);
                Instance.GoAroundPatternWidth = Mathf.Clamp(Instance.GoAroundPatternWidth, 250f, 750f);
                Instance.MaxGoAroundAttempts = Mathf.Clamp(Instance.MaxGoAroundAttempts, 1, 5);
                Instance.VanillaGoAroundDetectionRange = Mathf.Clamp(Instance.VanillaGoAroundDetectionRange, 200f, 1200f);
                ClampAdvancedValues();
                XmlSerializer serializer = new XmlSerializer(typeof(HoldShortConfig));
                using (StreamWriter writer = new StreamWriter(ConfigPath))
                {
                    serializer.Serialize(writer, Instance);
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[HoldShort] Could not save config: " + ex.Message);
            }
        }

        private static void ClampAdvancedValues()
        {
            Instance.MaxTaxiSpeed = Mathf.Clamp(Instance.MaxTaxiSpeed, 1f, 100f);
            Instance.StopAnchorSpeedThreshold = Mathf.Clamp(Instance.StopAnchorSpeedThreshold, 0.01f, 5f);
            Instance.SmoothDecelBase = Mathf.Clamp(Instance.SmoothDecelBase, 0f, 20f);
            Instance.SmoothDecelLinear = Mathf.Clamp(Instance.SmoothDecelLinear, 0f, 2f);
            Instance.MaxTakeoffReservationHoldSeconds = Mathf.Clamp(Instance.MaxTakeoffReservationHoldSeconds, 5f, 600f);
            Instance.PerVehicleHoldAuditIntervalSeconds = Mathf.Clamp(Instance.PerVehicleHoldAuditIntervalSeconds, 0.1f, 10f);
            Instance.MaxStuckHoldSeconds = Mathf.Clamp(Instance.MaxStuckHoldSeconds, 5f, 600f);
            Instance.LandedGateStopSeconds = Mathf.Clamp(Instance.LandedGateStopSeconds, 0f, 300f);
            Instance.RunwayCenterlineHalfWidth = Mathf.Clamp(Instance.RunwayCenterlineHalfWidth, 1f, 100f);
            Instance.IntersectionPassRadiusMeters = Mathf.Clamp(Instance.IntersectionPassRadiusMeters, 1f, 100f);
            Instance.MinRunwayTravelAlignmentDot = Mathf.Clamp(Instance.MinRunwayTravelAlignmentDot, -1f, 1f);
            Instance.FinalMarkerPassBufferMeters = Mathf.Clamp(Instance.FinalMarkerPassBufferMeters, 0f, 100f);
            Instance.CrossingCompletionClearDistance = Mathf.Clamp(Instance.CrossingCompletionClearDistance, 1f, 200f);
            Instance.VanillaCorridorHalfWidth = Mathf.Clamp(Instance.VanillaCorridorHalfWidth, 1f, 200f);
            Instance.VanillaSameOrLowerAltitudeMargin = Mathf.Clamp(Instance.VanillaSameOrLowerAltitudeMargin, 0f, 20f);
            Instance.VanillaExitWaitElevationTolerance = Mathf.Clamp(Instance.VanillaExitWaitElevationTolerance, 0f, 50f);
            Instance.VanillaMinCheckAgl = Mathf.Clamp(Instance.VanillaMinCheckAgl, 0f, 100f);
            Instance.VanillaTriggerAglTarget = Mathf.Clamp(Instance.VanillaTriggerAglTarget, 1f, 500f);
            Instance.VanillaMaxCheckAgl = Mathf.Clamp(Instance.VanillaMaxCheckAgl, 1f, 1000f);
            Instance.VanillaMapBoundaryLimit = Mathf.Clamp(Instance.VanillaMapBoundaryLimit, 1000f, 20000f);
            Instance.ClimbPitchDeg = Mathf.Clamp(Instance.ClimbPitchDeg, 0f, 45f);
            Instance.GlideslopeAngleDeg = Mathf.Clamp(Instance.GlideslopeAngleDeg, 1f, 45f);
            Instance.MinFinalApproachDistanceMeters = Mathf.Clamp(Instance.MinFinalApproachDistanceMeters, 100f, 10000f);
            Instance.PatternVarianceRatio = Mathf.Clamp(Instance.PatternVarianceRatio, 0f, 1f);
            Instance.WaypointArrivalRadiusMeters = Mathf.Clamp(Instance.WaypointArrivalRadiusMeters, 10f, 1000f);
            Instance.MaxGoAroundTotalDurationSeconds = Mathf.Clamp(Instance.MaxGoAroundTotalDurationSeconds, 10f, 600f);
        }
    }

    // ==========================================
    // 2. LIFECYCLE & ROBUST HARMONY PATCHING
    // ==========================================
    public class HoldShortLoadingExtension : LoadingExtensionBase
    {
        private const string HarmonyId = "com.mistermcd.cities.holdshort.v100p";
        private static Harmony _harmony;
        private static bool _isPatched = false;

        public override void OnLevelLoaded(LoadMode mode)
        {
            if (mode == LoadMode.LoadGame || mode == LoadMode.NewGame)
            {
                HoldShortConfig.Load();
                HoldShortManager.InitializeAirportMapping();
                ApplyPatches();
            }
        }

        public override void OnLevelUnloading()
        {
            if (_isPatched && !ReferenceEquals(_harmony, null))
            {
                _harmony.UnpatchAll(HarmonyId);
                _harmony = null;
                _isPatched = false;
                HoldShortManager.Cleanup();
                HoldShortPatch.ResetDiagnostics();
            }
        }

        private static MethodInfo FindSixParamSimulationStep(Type targetType, bool declaredOnly)
        {
            if (ReferenceEquals(targetType, null)) return null;

            BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
            if (declaredOnly) flags |= BindingFlags.DeclaredOnly;

            MethodInfo[] methods = targetType.GetMethods(flags);
            for (int i = 0; i < methods.Length; i++)
            {
                MethodInfo m = methods[i];
                if (m.Name == "SimulationStep")
                {
                    ParameterInfo[] p = m.GetParameters();
                    if (p.Length == 6 &&
                        !ReferenceEquals(p[0].ParameterType, null) && p[0].ParameterType.Name == "UInt16" &&
                        !ReferenceEquals(p[1].ParameterType, null) && p[1].ParameterType.Name.Contains("Vehicle") &&
                        !ReferenceEquals(p[2].ParameterType, null) && p[2].ParameterType.Name.Contains("Frame"))
                    {
                        return m;
                    }
                }
            }

            return null;
        }

        private static void ApplyPatches()
        {
            if (_isPatched) return;
            try
            {
                HoldShortConfig.Load();
                _harmony = new Harmony(HarmonyId);

                MethodInfo prefixMethod = AccessTools.Method(typeof(HoldShortPatch), nameof(HoldShortPatch.SimulationStepPrefix));
                if (ReferenceEquals(prefixMethod, null))
                {
                    Debug.LogError("[HoldShort] Failed to find SimulationStepPrefix method.");
                    return;
                }

                int patchedCount = 0;
                HashSet<MethodInfo> patchedMethods = new HashSet<MethodInfo>();

                MethodInfo postfixMethod = AccessTools.Method(typeof(HoldShortPatch), nameof(HoldShortPatch.SimulationStepPostfix));
                HarmonyMethod prefixHM = new HarmonyMethod(prefixMethod);
                HarmonyMethod postfixHM = !ReferenceEquals(postfixMethod, null) ? new HarmonyMethod(postfixMethod) : null;

                MethodInfo vehicleStep = FindSixParamSimulationStep(typeof(VehicleAI), false);
                if (!ReferenceEquals(vehicleStep, null) && patchedMethods.Add(vehicleStep))
                {
                    _harmony.Patch(vehicleStep, prefix: prefixHM, postfix: postfixHM);
                    patchedCount++;
                }

                Assembly[] assemblies = AppDomain.CurrentDomain.GetAssemblies();
                for (int a = 0; a < assemblies.Length; a++)
                {
                    Type[] types;
                    try { types = assemblies[a].GetTypes(); } catch { continue; }

                    for (int t = 0; t < types.Length; t++)
                    {
                        Type type = types[t];
                        if (type.IsAbstract) continue;
                        if (typeof(PassengerPlaneAI).IsAssignableFrom(type) || typeof(CargoPlaneAI).IsAssignableFrom(type) ||
                            type.Name.Contains("PassengerPlaneAI") || type.Name.Contains("CargoPlaneAI"))
                        {
                            MethodInfo declaredStep = FindSixParamSimulationStep(type, true);
                            if (!ReferenceEquals(declaredStep, null) && patchedMethods.Add(declaredStep))
                            {
                                _harmony.Patch(declaredStep, prefix: prefixHM, postfix: postfixHM);
                                patchedCount++;
                            }
                        }
                    }
                }

                if (patchedCount > 0)
                {
                    _isPatched = true;
                    Debug.Log(string.Format("[HoldShort] ({0}) Successfully applied {1} simulation step patches.", ModEntry.ModVersion, patchedCount));
                }
                else
                {
                    Debug.LogError("[HoldShort] Failed to locate any 6-parameter SimulationStep methods.");
                }
            }
            catch (Exception ex)
            {
                Debug.LogError("[HoldShort] Patch exception: " + ex);
            }
        }
    }

    // ==========================================
    // 3. AIRPORT MAPPING & RUNWAY OCCUPANCY STATE
    // ==========================================
    public struct RunwayGroupInfo
    {
        public List<ushort> SegmentIDs;
        public Vector2 TravelDirXZ;
        public Vector2 ApproachStartXZ;
        public Vector2 RunwayEndXZ;
        public Vector2 MidpointXZ;
        public float MidpointY;
        public float RunwayLengthAlong;
        public bool HasIntersection;
        public float LastIntersectionDistAlong;
        public ushort EntryNodeID;
        public Vector3 EntryNodePos;
        public List<ushort> EntryTaxiwaySegmentIDs;
        public List<int> ProtectedMarkerIndices;
        public Vector2 FinalMarkerXZ;
        public float FinalMarkerAlongFromStart;
        public bool HasFinalMarkerAlong;
    }

    public struct RunwayIntersection
    {
        public Vector3 Position;
        public int RunwayA;
        public int RunwayB;
    }

    public static class HoldShortManager
    {
        private const float MarkerRunwayAssociationDefaultDistXZ = 48f;
        private const float MarkerRunwayAssociationExtraAllowanceXZ = 20f;
        public const float MarkerRunwayAssociationMaxDistXZ =
            MarkerRunwayAssociationDefaultDistXZ + MarkerRunwayAssociationExtraAllowanceXZ;

        public static List<Vector3> HoldShortMarkers = new List<Vector3>();
        public static List<int> HoldShortMarkerRunwayGroups = new List<int>();
        public static List<RunwayGroupInfo> MappedRunways = new List<RunwayGroupInfo>();
        public static List<RunwayIntersection> MappedRunwayIntersections = new List<RunwayIntersection>();
        public static Dictionary<ushort, int> EntryTaxiwaySegmentToRunway = new Dictionary<ushort, int>();

        public struct VehicleSnapshot
        {
            public ushort ID;
            public bool IsCreatedValid;
            public bool IsTargetPlane;
            public AircraftOriginKind OriginKind;
            public bool IsLanding;
            public bool IsTakingOff;
            public bool IsFlying;
            public float SpeedSqr;
            public Vector3 Position;
            public Vector3 Velocity;
        }

        public static readonly VehicleSnapshot[] VehicleSnapshots = new VehicleSnapshot[VehicleManager.MAX_VEHICLE_COUNT];
        public static readonly ushort[] ActivePlaneIDs = new ushort[VehicleManager.MAX_VEHICLE_COUNT];
        public static int ActivePlaneCount = 0;
        public static float[] RunwayAltitudeY = new float[0];

        private static readonly StringBuilder _logBuilder = new StringBuilder(256);

        public static void RefreshVehicleSnapshots()
        {
            VehicleManager vm = VehicleManager.instance;
            if (ReferenceEquals(vm, null)) return;

            Vehicle[] vehicles = vm.m_vehicles.m_buffer;
            int len = Math.Min(vehicles.Length, VehicleSnapshots.Length);
            int activeCount = 0;

            for (int i = 0; i < len; i++)
            {
                ushort id = (ushort)i;
                ref Vehicle v = ref vehicles[i];
                VehicleSnapshot snap = default;
                snap.ID = id;

                bool createdValid = (v.m_flags & Vehicle.Flags.Created) != 0 && (v.m_flags & Vehicle.Flags.Deleted) == 0;
                snap.IsCreatedValid = createdValid;

                if (createdValid)
                {
                    VehicleAI ai = v.Info?.m_vehicleAI;
                    if (!ReferenceEquals(ai, null) && ((ai is PassengerPlaneAI) || (ai is CargoPlaneAI)))
                    {
                        bool isGoingAround = HoldShortPatch.IsGoingAround(id);
                        Vector3 pos = v.GetLastFramePosition();
                        bool isLanding = (v.m_flags & Vehicle.Flags.Landing) != 0;
                        bool isTakingOff = (v.m_flags & Vehicle.Flags.TakingOff) != 0;
                        bool isFlying = (v.m_flags & Vehicle.Flags.Flying) != 0;

                        AircraftOriginKind origin = HoldShortPatch.ClassifyAircraftOrigin(
                            id, ref v, pos, isLanding, isTakingOff, isFlying, isGoingAround);

                        if (origin != AircraftOriginKind.Ignored)
                        {
                            bool inHold = HoldShortPatch.IsAircraftInStationaryHold(id);
                            snap.IsTargetPlane = true;
                            snap.OriginKind = origin;
                            snap.IsLanding = isLanding;
                            snap.IsTakingOff = isTakingOff;
                            snap.IsFlying = isFlying;
                            if (inHold)
                            {
                                snap.Velocity = Vector3.zero;
                                snap.SpeedSqr = 0f;
                            }
                            else
                            {
                                Vector3 lastVel = v.GetLastFrameVelocity();
                                float f0Sqr = v.m_frame0.m_velocity.sqrMagnitude;
                                float f1Sqr = v.m_frame1.m_velocity.sqrMagnitude;
                                Vector3 frameVel = f1Sqr > f0Sqr ? v.m_frame1.m_velocity : v.m_frame0.m_velocity;
                                float frameSqr = Math.Max(f0Sqr, f1Sqr);
                                float lastSqr = lastVel.sqrMagnitude;
                                snap.Velocity = frameSqr > lastSqr ? frameVel : lastVel;
                                snap.SpeedSqr = Math.Max(lastSqr, frameSqr);
                            }
                            snap.Position = pos;
                            ActivePlaneIDs[activeCount++] = id;
                        }
                    }
                }

                VehicleSnapshots[i] = snap;
            }

            ActivePlaneCount = activeCount;
        }

        public static void InitializeAirportMapping()
        {
            CacheHoldShortMarkers();
            MapRunwaysAndIntersections();
            RefreshVehicleSnapshots();

            if (HoldShortConfig.Instance.EnableDebugLogging)
            {
                PrintMappedIntersections();
            }
        }

        public static void ResetAllModState(bool reinitializeIfEnabled)
        {
            Cleanup();
            HoldShortPatch.ResetDiagnostics();

            if (reinitializeIfEnabled && Singleton<SimulationManager>.exists)
            {
                InitializeAirportMapping();
            }

            if (HoldShortConfig.Instance.EnableDebugLogging)
            {
                Debug.Log(string.Format("[HoldShort] ({0}) Reset all mod objects, lists, and dictionaries (enabled={1}).",
                    ModEntry.ModVersion, reinitializeIfEnabled));
            }
        }

        private static string FormatUshortList(List<ushort> ids)
        {
            if (ids == null || ids.Count == 0) return "none";
            _logBuilder.Length = 0;
            for (int i = 0; i < ids.Count; i++)
            {
                if (i > 0) _logBuilder.Append(',');
                _logBuilder.Append(ids[i]);
            }
            return _logBuilder.ToString();
        }

        public static void PrintMappedIntersections()
        {
            Debug.Log("[HoldShort] [DLC] ===== AIRPORT MAPPING REPORT (" + ModEntry.ModVersion + ") =====");
            Debug.Log(string.Format("[HoldShort] [DLC] Cached Hold-Short Markers (661138420): {0}", HoldShortMarkers.Count));
            int orphanMarkerCount = 0;
            for (int i = 0; i < HoldShortMarkers.Count; i++)
            {
                int grp = i < HoldShortMarkerRunwayGroups.Count ? HoldShortMarkerRunwayGroups[i] : -1;
                if (grp < 0) orphanMarkerCount++;
                Debug.Log(string.Format("[HoldShort] [DLC]   Marker #{0} at position: {1} -> Protects {2}",
                    i + 1, HoldShortMarkers[i], grp >= 0 ? string.Format("Runway #{0}", grp + 1) : "none"));
            }

            Debug.Log(string.Format("[HoldShort] [DLC] Mapped One-Way Runways: {0}", MappedRunways.Count));
            for (int i = 0; i < MappedRunways.Count; i++)
            {
                RunwayGroupInfo r = MappedRunways[i];
                string entrySegStr = FormatUshortList(r.EntryTaxiwaySegmentIDs);
                int markerCnt = r.ProtectedMarkerIndices != null ? r.ProtectedMarkerIndices.Count : 0;
                Debug.Log(string.Format("[HoldShort] [DLC]   Runway #{0}: {1} segs, Length={2:F1}m, Midpoint=({3:F1}, {4:F1}, {5:F1}), Markers={6}, FinalMarkerAlong={7:F1}m, Intersecting={8}, EntryNode=#{9}, EntryTaxiways=[{10}], Dir=({11:F2}, {12:F2})",
                    i + 1, r.SegmentIDs.Count, r.RunwayLengthAlong, r.MidpointXZ.x, r.MidpointY, r.MidpointXZ.y,
                    markerCnt, r.HasFinalMarkerAlong ? r.FinalMarkerAlongFromStart : 0f,
                    r.HasIntersection ? "Yes" : "No (1/2 release)", r.EntryNodeID, entrySegStr, r.TravelDirXZ.x, r.TravelDirXZ.y));
            }

            Debug.Log(string.Format("[HoldShort] [DLC] Mapped Runway Intersections: {0}", MappedRunwayIntersections.Count));
            for (int i = 0; i < MappedRunwayIntersections.Count; i++)
            {
                RunwayIntersection inter = MappedRunwayIntersections[i];
                Debug.Log(string.Format("[HoldShort] [DLC]   Intersection #{0} at position: {1} (Runway #{2} & Runway #{3})",
                    i + 1, inter.Position, inter.RunwayA + 1, inter.RunwayB + 1));
            }
            if (orphanMarkerCount > 0)
            {
                Debug.Log(string.Format("[HoldShort] [DLC] NOTE: {0} orphan hold-short marker(s) are more than {1:F0}m from any runway. Move orphaned markers closer to a runway.",
                    orphanMarkerCount, MarkerRunwayAssociationMaxDistXZ));
            }
            Debug.Log("[HoldShort] [DLC] ==========================================");
        }

        private static void CacheHoldShortMarkers()
        {
            HoldShortMarkers.Clear();
            HoldShortMarkerRunwayGroups.Clear();
            BuildingManager instance = BuildingManager.instance;
            if (ReferenceEquals(instance, null)) return;

            NetManager netManager = NetManager.instance;
            NetNode[] nodes = netManager?.m_nodes?.m_buffer;

            Building[] buildings = instance.m_buildings.m_buffer;
            for (int i = 0; i < buildings.Length; i++)
            {
                ref Building building = ref buildings[i];
                if ((building.m_flags & Building.Flags.Created) != 0 && !ReferenceEquals(building.Info, null))
                {
                    string name = building.Info.name;
                    if (!string.IsNullOrEmpty(name) && name.Contains("661138420"))
                    {
                        Vector3 rawPos = building.m_position;
                        Vector3 snappedPos = rawPos;
                        if (nodes != null)
                        {
                            float minNodeDistSqr = 25f;
                            for (int n = 0; n < nodes.Length; n++)
                            {
                                ref NetNode node = ref nodes[n];
                                if ((node.m_flags & NetNode.Flags.Created) == 0) continue;
                                float dSqr = (node.m_position - rawPos).sqrMagnitude;
                                if (dSqr < minNodeDistSqr)
                                {
                                    minNodeDistSqr = dSqr;
                                    snappedPos = node.m_position;
                                }
                            }
                        }
                        HoldShortMarkers.Add(snappedPos);
                        HoldShortMarkerRunwayGroups.Add(-1);
                    }
                }
            }
        }

        public static int FindNearestRunwayGroup(Vector3 pos, float maxDistanceXZ)
        {
            int bestGroup = -1;
            float bestDistSqr = maxDistanceXZ * maxDistanceXZ;
            for (int g = 0; g < MappedRunways.Count; g++)
            {
                List<ushort> group = MappedRunways[g].SegmentIDs;
                for (int i = 0; i < group.Count; i++)
                {
                    GetSegmentPoints(group[i], out Vector3 start, out Vector3 end);
                    float dSqr = DistanceToSegmentSqrXZ(pos, start, end);
                    if (dSqr <= bestDistSqr)
                    {
                        bestDistSqr = dSqr;
                        bestGroup = g;
                    }
                }
            }
            return bestGroup;
        }

        private static void LinkMarkersToNearestRunways()
        {
            for (int r = 0; r < MappedRunways.Count; r++)
            {
                RunwayGroupInfo rg = MappedRunways[r];
                if (rg.ProtectedMarkerIndices == null)
                {
                    rg.ProtectedMarkerIndices = new List<int>();
                }
                else
                {
                    rg.ProtectedMarkerIndices.Clear();
                }
                rg.HasFinalMarkerAlong = false;
                rg.FinalMarkerXZ = Vector2.zero;
                rg.FinalMarkerAlongFromStart = float.MinValue;
                MappedRunways[r] = rg;
            }

            for (int i = 0; i < HoldShortMarkers.Count && i < HoldShortMarkerRunwayGroups.Count; i++)
            {
                Vector3 mPos = HoldShortMarkers[i];
                int grp = FindNearestRunwayGroup(mPos, MarkerRunwayAssociationMaxDistXZ);
                HoldShortMarkerRunwayGroups[i] = grp;

                if (grp >= 0 && grp < MappedRunways.Count)
                {
                    RunwayGroupInfo rg = MappedRunways[grp];
                    int oneBasedMarkerIdx = i + 1;
                    if (!rg.ProtectedMarkerIndices.Contains(oneBasedMarkerIdx))
                    {
                        rg.ProtectedMarkerIndices.Add(oneBasedMarkerIdx);
                    }

                    if (rg.TravelDirXZ.sqrMagnitude > 0.0001f)
                    {
                        float along = (mPos.x - rg.ApproachStartXZ.x) * rg.TravelDirXZ.x +
                                      (mPos.z - rg.ApproachStartXZ.y) * rg.TravelDirXZ.y;
                        if (!rg.HasFinalMarkerAlong || along > rg.FinalMarkerAlongFromStart)
                        {
                            rg.HasFinalMarkerAlong = true;
                            rg.FinalMarkerXZ = new Vector2(mPos.x, mPos.z);
                            rg.FinalMarkerAlongFromStart = along;
                        }
                    }

                    MappedRunways[grp] = rg;
                }
            }
        }

        public static bool RunwayHasProtectedMarkers(int runwayGroup)
        {
            if (runwayGroup < 0 || runwayGroup >= MappedRunways.Count) return false;
            RunwayGroupInfo r = MappedRunways[runwayGroup];
            return r.ProtectedMarkerIndices != null && r.ProtectedMarkerIndices.Count > 0;
        }

        public static bool HasPassedFinalMarkerAlongRunway(int runwayGroup, Vector3 currentPos, float bufferMeters = 4.0f)
        {
            if (runwayGroup < 0 || runwayGroup >= MappedRunways.Count) return false;
            RunwayGroupInfo r = MappedRunways[runwayGroup];
            if (!r.HasFinalMarkerAlong || r.ProtectedMarkerIndices == null || r.ProtectedMarkerIndices.Count == 0)
            {
                return false;
            }
            if (r.TravelDirXZ.sqrMagnitude < 0.0001f) return false;

            float curAlong = (currentPos.x - r.ApproachStartXZ.x) * r.TravelDirXZ.x +
                             (currentPos.z - r.ApproachStartXZ.y) * r.TravelDirXZ.y;
            float passageTolerance = Mathf.Max(2.0f, Mathf.Min(bufferMeters, 8.0f));
            if (curAlong < (r.FinalMarkerAlongFromStart + passageTolerance))
            {
                return false;
            }

            float markerDeltaX = currentPos.x - r.FinalMarkerXZ.x;
            float markerDeltaZ = currentPos.z - r.FinalMarkerXZ.y;
            float markerReach = MarkerRunwayAssociationMaxDistXZ + passageTolerance;
            if ((markerDeltaX * markerDeltaX + markerDeltaZ * markerDeltaZ) > markerReach * markerReach)
            {
                return false;
            }

            float lateralFromRunway = Mathf.Abs((currentPos.x - r.ApproachStartXZ.x) * r.TravelDirXZ.y -
                                                (currentPos.z - r.ApproachStartXZ.y) * r.TravelDirXZ.x);
            if (lateralFromRunway > MarkerRunwayAssociationMaxDistXZ)
            {
                return false;
            }

            return true;
        }

        public static bool HasPassedRunwayMidpoint(int runwayGroup, Vector3 currentPos)
        {
            if (runwayGroup < 0 || runwayGroup >= MappedRunways.Count) return false;
            RunwayGroupInfo r = MappedRunways[runwayGroup];
            if (r.HasIntersection) return false;
            if (r.TravelDirXZ.sqrMagnitude < 0.0001f) return false;

            float alongPastMid = (currentPos.x - r.MidpointXZ.x) * r.TravelDirXZ.x +
                                 (currentPos.z - r.MidpointXZ.y) * r.TravelDirXZ.y;
            return alongPastMid >= 0f;
        }

        private static Vector2 ComputeConsistentRunwayDirection(
            List<ushort> group, NetSegment[] segments, NetNode[] nodes, HashSet<ushort> groupSegmentSet, out Vector2 anchorXZ)
        {
            anchorXZ = Vector2.zero;
            Vector2 sumFlow = Vector2.zero;
            int invertVotes = 0;
            int forwardVotes = 0;

            for (int i = 0; i < group.Count; i++)
            {
                ushort segId = group[i];
                if (segId == 0 || segId >= segments.Length) continue;
                ref NetSegment seg = ref segments[segId];
                GetSegmentPoints(segId, out Vector3 pA, out Vector3 pB);
                if (i == 0)
                {
                    anchorXZ = new Vector2(pA.x, pA.z);
                }

                float dx = pB.x - pA.x;
                float dz = pB.z - pA.z;
                float lenSqr = dx * dx + dz * dz;
                if (lenSqr < 0.0001f) continue;

                float inv = 1f / Mathf.Sqrt(lenSqr);
                Vector2 flow = new Vector2(dx * inv, dz * inv);
                if ((seg.m_flags & NetSegment.Flags.Invert) != 0)
                {
                    flow = -flow;
                    invertVotes++;
                }
                else
                {
                    forwardVotes++;
                }

                if (sumFlow.sqrMagnitude > 0.0001f && Vector2.Dot(sumFlow.normalized, flow) < 0f)
                {
                    flow = -flow;
                }
                sumFlow += flow;
            }

            Vector2 dir = sumFlow.sqrMagnitude > 0.0001f ? sumFlow.normalized : Vector2.right;

            ushort minNode = 0, maxNode = 0;
            float minProj = float.MaxValue, maxProj = float.MinValue;
            int terminalCount = 0;

            for (int i = 0; i < group.Count; i++)
            {
                ushort segId = group[i];
                if (segId == 0 || segId >= segments.Length) continue;
                ref NetSegment seg = ref segments[segId];
                ushort n0 = seg.m_startNode;
                ushort n1 = seg.m_endNode;
                for (int e = 0; e < 2; e++)
                {
                    ushort nId = e == 0 ? n0 : n1;
                    if (nId == 0 || nId >= nodes.Length) continue;
                    ref NetNode node = ref nodes[nId];
                    if ((node.m_flags & NetNode.Flags.Created) == 0) continue;

                    bool connectsOutside = false;
                    for (int s = 0; s < 8; s++)
                    {
                        ushort conn = node.GetSegment(s);
                        if (conn != 0 && !groupSegmentSet.Contains(conn))
                        {
                            connectsOutside = true;
                            break;
                        }
                    }
                    if (!connectsOutside) continue;

                    terminalCount++;
                    Vector2 nXZ = new Vector2(node.m_position.x, node.m_position.z);
                    float proj = Vector2.Dot(nXZ - anchorXZ, dir);
                    if (proj < minProj) { minProj = proj; minNode = nId; }
                    if (proj > maxProj) { maxProj = proj; maxNode = nId; }
                }
            }

            VehicleManager vm = VehicleManager.instance;
            if (!ReferenceEquals(vm, null) && terminalCount >= 2 && minNode != maxNode && minNode < nodes.Length && maxNode < nodes.Length)
            {
                Vector2 minXZ = new Vector2(nodes[minNode].m_position.x, nodes[minNode].m_position.z);
                Vector2 maxXZ = new Vector2(nodes[maxNode].m_position.x, nodes[maxNode].m_position.z);
                Vector2 minToMax = (maxXZ - minXZ).normalized;

                float votesTowardMax = 0f;
                Vehicle[] vBuf = vm.m_vehicles.m_buffer;
                for (int vIdx = 0; vIdx < vBuf.Length; vIdx++)
                {
                    ref Vehicle v = ref vBuf[vIdx];
                    if ((v.m_flags & (Vehicle.Flags.Created | Vehicle.Flags.Deleted)) != Vehicle.Flags.Created) continue;
                    if ((v.m_flags & (Vehicle.Flags.TakingOff | Vehicle.Flags.Landing)) == 0 && v.m_frame0.m_velocity.sqrMagnitude < 4f) continue;

                    Vector3 vp = v.GetLastFramePosition();
                    float nearScore = float.MaxValue;
                    for (int g = 0; g < group.Count; g++)
                    {
                        GetSegmentPoints(group[g], out Vector3 sA, out Vector3 sB);
                        float d = DistanceToSegmentXZ(vp, sA, sB);
                        if (d < nearScore) nearScore = d;
                    }
                    if (nearScore <= 45f)
                    {
                        Vector3 vel = v.GetLastFrameVelocity();
                        if (vel.sqrMagnitude < 1f) vel = v.m_frame0.m_velocity;
                        float align = vel.x * minToMax.x + vel.z * minToMax.y;
                        if (Mathf.Abs(align) > 0.25f)
                        {
                            votesTowardMax += align;
                        }
                    }
                }

                if (Mathf.Abs(votesTowardMax) > 0.5f)
                {
                    dir = votesTowardMax > 0f ? minToMax : -minToMax;
                    return dir.normalized;
                }
            }

            if (terminalCount >= 2 && minNode != maxNode && invertVotes == 0 && forwardVotes == 0)
            {
                int taxiAtMin = CountConnectedTaxiways(minNode, nodes, segments, groupSegmentSet);
                int taxiAtMax = CountConnectedTaxiways(maxNode, nodes, segments, groupSegmentSet);
                if (taxiAtMax > taxiAtMin)
                {
                    dir = -dir;
                }
            }

            return dir.normalized;
        }

        private static bool IsTaxiwayFlowIntoNode(ref NetSegment segment, ushort nodeId)
        {
            bool reachesEndNode = segment.m_endNode == nodeId;
            return (segment.m_flags & NetSegment.Flags.Invert) != 0
                ? !reachesEndNode
                : reachesEndNode;
        }

        private static ushort FindTakeoffEntryNode(
            List<ushort> group, NetSegment[] segments, NetNode[] nodes,
            HashSet<ushort> groupSegmentSet, Vector2 preferredDirection, Vector2 anchorXZ)
        {
            ushort bestNode = 0;
            float bestScore = float.MinValue;
            float bestProjection = float.MaxValue;
            HashSet<ushort> examinedNodes = new HashSet<ushort>();

            for (int i = 0; i < group.Count; i++)
            {
                ushort runwaySegmentId = group[i];
                if (runwaySegmentId == 0 || runwaySegmentId >= segments.Length) continue;
                ref NetSegment runwaySegment = ref segments[runwaySegmentId];

                for (int endpoint = 0; endpoint < 2; endpoint++)
                {
                    ushort nodeId = endpoint == 0 ? runwaySegment.m_startNode : runwaySegment.m_endNode;
                    if (nodeId == 0 || nodeId >= nodes.Length || !examinedNodes.Add(nodeId)) continue;
                    if (CountConnectedTaxiways(nodeId, nodes, segments, groupSegmentSet) == 0) continue;

                    ref NetNode node = ref nodes[nodeId];
                    int incoming = 0;
                    int outgoing = 0;
                    for (int slot = 0; slot < 8; slot++)
                    {
                        ushort connectedId = node.GetSegment(slot);
                        if (connectedId == 0 || connectedId >= segments.Length || groupSegmentSet.Contains(connectedId)) continue;
                        ref NetSegment connected = ref segments[connectedId];
                        if ((connected.m_flags & NetSegment.Flags.Created) == 0 || ReferenceEquals(connected.Info, null)) continue;
                        string connectedName = connected.Info.name ?? string.Empty;
                        if (connectedName.Contains("Airport Area Runway")) continue;

                        if (IsTaxiwayFlowIntoNode(ref connected, nodeId)) incoming++;
                        else outgoing++;
                    }

                    float score = (incoming - outgoing) * 10f + incoming;
                    float projection = (node.m_position.x - anchorXZ.x) * preferredDirection.x +
                                       (node.m_position.z - anchorXZ.y) * preferredDirection.y;
                    if (score > bestScore ||
                        (Mathf.Abs(score - bestScore) < 0.001f && projection < bestProjection))
                    {
                        bestScore = score;
                        bestProjection = projection;
                        bestNode = nodeId;
                    }
                }
            }

            return bestNode;
        }

        public static void MapRunwaysAndIntersections()
        {
            MappedRunways.Clear();
            MappedRunwayIntersections.Clear();
            EntryTaxiwaySegmentToRunway.Clear();

            NetManager netManager = NetManager.instance;
            if (ReferenceEquals(netManager, null)) return;

            NetSegment[] segments = netManager.m_segments.m_buffer;
            NetNode[] nodes = netManager.m_nodes.m_buffer;
            List<ushort> runwaySegmentIDs = new List<ushort>();

            for (int i = 1; i < segments.Length; i++)
            {
                ref NetSegment segment = ref segments[i];
                if ((segment.m_flags & NetSegment.Flags.Created) == 0 || ReferenceEquals(segment.Info, null)) continue;

                string netName = segment.Info.name;
                if (string.IsNullOrEmpty(netName) || !netName.Contains("Airport Area Runway")) continue;
                if (segment.m_startNode == 0 || segment.m_startNode >= nodes.Length ||
                    segment.m_endNode == 0 || segment.m_endNode >= nodes.Length) continue;

                Vector3 midPos = (nodes[segment.m_startNode].m_position + nodes[segment.m_endNode].m_position) * 0.5f;
                if (GetAirportParkId(midPos) == 0) continue;

                runwaySegmentIDs.Add((ushort)i);
            }

            Dictionary<ushort, List<ushort>> nodeToRunwaySegments = new Dictionary<ushort, List<ushort>>();
            for (int idx = 0; idx < runwaySegmentIDs.Count; idx++)
            {
                ushort segId = runwaySegmentIDs[idx];
                ref NetSegment seg = ref segments[segId];
                if (!nodeToRunwaySegments.TryGetValue(seg.m_startNode, out List<ushort> startList))
                {
                    startList = new List<ushort>();
                    nodeToRunwaySegments[seg.m_startNode] = startList;
                }
                startList.Add(segId);

                if (!nodeToRunwaySegments.TryGetValue(seg.m_endNode, out List<ushort> endList))
                {
                    endList = new List<ushort>();
                    nodeToRunwaySegments[seg.m_endNode] = endList;
                }
                endList.Add(segId);
            }

            HashSet<ushort> visitedSegments = new HashSet<ushort>();
            Queue<ushort> queue = new Queue<ushort>();

            for (int sIdx = 0; sIdx < runwaySegmentIDs.Count; sIdx++)
            {
                ushort segId = runwaySegmentIDs[sIdx];
                if (visitedSegments.Contains(segId)) continue;

                List<ushort> group = new List<ushort>();
                queue.Clear();
                queue.Enqueue(segId);
                visitedSegments.Add(segId);

                while (queue.Count > 0)
                {
                    ushort currentId = queue.Dequeue();
                    group.Add(currentId);
                    ref NetSegment curSeg = ref segments[currentId];
                    GetSegmentVector(currentId, out Vector3 curDir);

                    ushort n0 = curSeg.m_startNode;
                    ushort n1 = curSeg.m_endNode;
                    for (int e = 0; e < 2; e++)
                    {
                        ushort epNode = e == 0 ? n0 : n1;
                        if (!nodeToRunwaySegments.TryGetValue(epNode, out List<ushort> neighbors)) continue;
                        for (int nIdx = 0; nIdx < neighbors.Count; nIdx++)
                        {
                            ushort otherId = neighbors[nIdx];
                            if (visitedSegments.Contains(otherId)) continue;

                            GetSegmentVector(otherId, out Vector3 otherDir);
                            if (Mathf.Abs(Vector3.Dot(curDir, otherDir)) > 0.85f)
                            {
                                visitedSegments.Add(otherId);
                                queue.Enqueue(otherId);
                            }
                        }
                    }
                }

                HashSet<ushort> groupSegmentSet = new HashSet<ushort>(group);
                Vector2 dir = ComputeConsistentRunwayDirection(group, segments, nodes, groupSegmentSet, out Vector2 anchor);

                float minProj = float.MaxValue;
                float maxProj = float.MinValue;
                Vector2 minPt = anchor;
                Vector2 maxPt = anchor;
                float sumY = 0f;
                int yCount = 0;

                for (int gIdx = 0; gIdx < group.Count; gIdx++)
                {
                    GetSegmentPoints(group[gIdx], out Vector3 pA, out Vector3 pB);
                    sumY += 0.5f * (pA.y + pB.y);
                    yCount++;

                    float projA = (pA.x - anchor.x) * dir.x + (pA.z - anchor.y) * dir.y;
                    if (projA < minProj) { minProj = projA; minPt = new Vector2(pA.x, pA.z); }
                    if (projA > maxProj) { maxProj = projA; maxPt = new Vector2(pA.x, pA.z); }

                    float projB = (pB.x - anchor.x) * dir.x + (pB.z - anchor.y) * dir.y;
                    if (projB < minProj) { minProj = projB; minPt = new Vector2(pB.x, pB.z); }
                    if (projB > maxProj) { maxProj = projB; maxPt = new Vector2(pB.x, pB.z); }
                }

                group.Sort((a, b) => {
                    GetSegmentPoints(a, out Vector3 a0, out Vector3 a1);
                    GetSegmentPoints(b, out Vector3 b0, out Vector3 b1);
                    float midA = 0.5f * (((a0.x - anchor.x) * dir.x + (a0.z - anchor.y) * dir.y) + ((a1.x - anchor.x) * dir.x + (a1.z - anchor.y) * dir.y));
                    float midB = 0.5f * (((b0.x - anchor.x) * dir.x + (b0.z - anchor.y) * dir.y) + ((b1.x - anchor.x) * dir.x + (b1.z - anchor.y) * dir.y));
                    return midA.CompareTo(midB);
                });

                int runwayIndex = MappedRunways.Count;
                ushort entryNodeId = FindTakeoffEntryNode(group, segments, nodes, groupSegmentSet, dir, anchor);
                Vector3 entryNodePos = entryNodeId != 0 && entryNodeId < nodes.Length
                    ? nodes[entryNodeId].m_position
                    : Vector3.zero;

                if (entryNodeId != 0)
                {
                    float entryProjection = (entryNodePos.x - anchor.x) * dir.x +
                                             (entryNodePos.z - anchor.y) * dir.y;
                    float farthestProjection = float.MinValue;
                    for (int gIdx = 0; gIdx < group.Count; gIdx++)
                    {
                        GetSegmentPoints(group[gIdx], out Vector3 pA, out Vector3 pB);
                        float projA = (pA.x - anchor.x) * dir.x + (pA.z - anchor.y) * dir.y;
                        float projB = (pB.x - anchor.x) * dir.x + (pB.z - anchor.y) * dir.y;
                        if (projA > farthestProjection) farthestProjection = projA;
                        if (projB > farthestProjection) farthestProjection = projB;
                    }

                    if (entryProjection > farthestProjection - 0.5f)
                    {
                        dir = -dir;
                    }
                }

                minProj = float.MaxValue;
                maxProj = float.MinValue;
                minPt = anchor;
                maxPt = anchor;
                for (int gIdx = 0; gIdx < group.Count; gIdx++)
                {
                    GetSegmentPoints(group[gIdx], out Vector3 pA, out Vector3 pB);
                    float projA = (pA.x - anchor.x) * dir.x + (pA.z - anchor.y) * dir.y;
                    if (projA < minProj) { minProj = projA; minPt = new Vector2(pA.x, pA.z); }
                    if (projA > maxProj) { maxProj = projA; maxPt = new Vector2(pA.x, pA.z); }

                    float projB = (pB.x - anchor.x) * dir.x + (pB.z - anchor.y) * dir.y;
                    if (projB < minProj) { minProj = projB; minPt = new Vector2(pB.x, pB.z); }
                    if (projB > maxProj) { maxProj = projB; maxPt = new Vector2(pB.x, pB.z); }
                }

                List<ushort> entryTaxiwaySegs = new List<ushort>();

                if (entryNodeId != 0 && entryNodeId < nodes.Length)
                {
                    ref NetNode entryNode = ref nodes[entryNodeId];
                    for (int s = 0; s < 8; s++)
                    {
                        ushort connSegId = entryNode.GetSegment(s);
                        if (connSegId == 0 || connSegId >= segments.Length || groupSegmentSet.Contains(connSegId)) continue;
                        ref NetSegment connSeg = ref segments[connSegId];
                        if ((connSeg.m_flags & NetSegment.Flags.Created) == 0) continue;
                        if (ReferenceEquals(connSeg.Info, null)) continue;

                        string connName = connSeg.Info.name ?? string.Empty;
                        if (connName.Contains("Airport Area Runway")) continue;

                        if (!entryTaxiwaySegs.Contains(connSegId))
                        {
                            entryTaxiwaySegs.Add(connSegId);
                        }
                        EntryTaxiwaySegmentToRunway[connSegId] = runwayIndex;
                    }
                }

                float alongSpan = Mathf.Max(0f, (maxPt.x - minPt.x) * dir.x + (maxPt.y - minPt.y) * dir.y);
                Vector2 midpointXZ = minPt + dir * (alongSpan * 0.5f);
                float midpointY = yCount > 0 ? (sumY / yCount) : 0f;

                MappedRunways.Add(new RunwayGroupInfo
                {
                    SegmentIDs = group,
                    TravelDirXZ = dir,
                    ApproachStartXZ = minPt,
                    RunwayEndXZ = maxPt,
                    MidpointXZ = midpointXZ,
                    MidpointY = midpointY,
                    RunwayLengthAlong = alongSpan,
                    HasIntersection = false,
                    LastIntersectionDistAlong = alongSpan,
                    EntryNodeID = entryNodeId,
                    EntryNodePos = entryNodePos,
                    EntryTaxiwaySegmentIDs = entryTaxiwaySegs,
                    ProtectedMarkerIndices = new List<int>(),
                    FinalMarkerAlongFromStart = float.MinValue,
                    FinalMarkerXZ = Vector2.zero,
                    HasFinalMarkerAlong = false
                });
            }

            List<RunwayIntersection> rawIntersections = new List<RunwayIntersection>();

            for (int g1 = 0; g1 < MappedRunways.Count; g1++)
            {
                for (int g2 = g1 + 1; g2 < MappedRunways.Count; g2++)
                {
                    List<ushort> groupA = MappedRunways[g1].SegmentIDs;
                    List<ushort> groupB = MappedRunways[g2].SegmentIDs;

                    for (int a = 0; a < groupA.Count; a++)
                    {
                        GetSegmentPoints(groupA[a], out Vector3 aStart, out Vector3 aEnd);

                        for (int b = 0; b < groupB.Count; b++)
                        {
                            GetSegmentPoints(groupB[b], out Vector3 bStart, out Vector3 bEnd);

                            if (LineIntersectionXZ(aStart, aEnd, bStart, bEnd, out Vector3 intersection))
                            {
                                rawIntersections.Add(new RunwayIntersection
                                {
                                    Position = intersection,
                                    RunwayA = g1,
                                    RunwayB = g2
                                });
                            }
                        }
                    }
                }
            }

            const float mergeThresholdSqr = 25f;
            for (int i = 0; i < rawIntersections.Count; i++)
            {
                bool isDuplicate = false;
                for (int j = 0; j < MappedRunwayIntersections.Count; j++)
                {
                    if ((rawIntersections[i].Position - MappedRunwayIntersections[j].Position).sqrMagnitude < mergeThresholdSqr)
                    {
                        isDuplicate = true;
                        break;
                    }
                }
                if (!isDuplicate)
                {
                    MappedRunwayIntersections.Add(rawIntersections[i]);
                }
            }

            int rCount = MappedRunways.Count;
            RunwayAltitudeY = new float[rCount];
            float[] maxInterDistPerRunway = new float[rCount];
            for (int r = 0; r < rCount; r++)
            {
                RunwayGroupInfo rg = MappedRunways[r];
                RunwayAltitudeY[r] = rg.MidpointY;
                maxInterDistPerRunway[r] = float.MinValue;
            }

            for (int i = 0; i < MappedRunwayIntersections.Count; i++)
            {
                RunwayIntersection inter = MappedRunwayIntersections[i];
                Vector2 interXZ = new Vector2(inter.Position.x, inter.Position.z);
                if (inter.RunwayA >= 0 && inter.RunwayA < rCount)
                {
                    RunwayGroupInfo rA = MappedRunways[inter.RunwayA];
                    rA.HasIntersection = true;
                    MappedRunways[inter.RunwayA] = rA;
                    float dA = (interXZ.x - rA.ApproachStartXZ.x) * rA.TravelDirXZ.x + (interXZ.y - rA.ApproachStartXZ.y) * rA.TravelDirXZ.y;
                    if (dA > maxInterDistPerRunway[inter.RunwayA]) maxInterDistPerRunway[inter.RunwayA] = dA;
                }
                if (inter.RunwayB >= 0 && inter.RunwayB < rCount)
                {
                    RunwayGroupInfo rB = MappedRunways[inter.RunwayB];
                    rB.HasIntersection = true;
                    MappedRunways[inter.RunwayB] = rB;
                    float dB = (interXZ.x - rB.ApproachStartXZ.x) * rB.TravelDirXZ.x + (interXZ.y - rB.ApproachStartXZ.y) * rB.TravelDirXZ.y;
                    if (dB > maxInterDistPerRunway[inter.RunwayB]) maxInterDistPerRunway[inter.RunwayB] = dB;
                }
            }

            for (int r = 0; r < rCount; r++)
            {
                if (maxInterDistPerRunway[r] > float.MinValue)
                {
                    RunwayGroupInfo updated = MappedRunways[r];
                    updated.LastIntersectionDistAlong = maxInterDistPerRunway[r];
                    MappedRunways[r] = updated;
                }
            }

            LinkMarkersToNearestRunways();
        }

        private static int CountConnectedTaxiways(ushort nodeId, NetNode[] nodes, NetSegment[] segments, HashSet<ushort> runwaySegs)
        {
            if (nodeId == 0 || nodeId >= nodes.Length) return 0;
            ref NetNode node = ref nodes[nodeId];
            if ((node.m_flags & NetNode.Flags.Created) == 0) return 0;

            int count = 0;
            for (int s = 0; s < 8; s++)
            {
                ushort connSegId = node.GetSegment(s);
                if (connSegId == 0 || connSegId >= segments.Length || runwaySegs.Contains(connSegId)) continue;
                ref NetSegment connSeg = ref segments[connSegId];
                if ((connSeg.m_flags & NetSegment.Flags.Created) == 0 || ReferenceEquals(connSeg.Info, null)) continue;
                string segName = connSeg.Info.name ?? string.Empty;
                if (!segName.Contains("Airport Area Runway"))
                {
                    count++;
                }
            }
            return count;
        }

        public static float DistanceToNetSegmentXZ(ushort segmentId, Vector3 point)
        {
            NetManager nm = NetManager.instance;
            if (ReferenceEquals(nm, null) || segmentId == 0) return float.MaxValue;
            NetSegment[] segments = nm.m_segments?.m_buffer;
            NetNode[] nodes = nm.m_nodes?.m_buffer;
            if (segments == null || nodes == null || segmentId >= segments.Length) return float.MaxValue;

            ref NetSegment seg = ref segments[segmentId];
            if ((seg.m_flags & NetSegment.Flags.Created) == 0) return float.MaxValue;
            if (seg.m_startNode == 0 || seg.m_startNode >= nodes.Length ||
                seg.m_endNode == 0 || seg.m_endNode >= nodes.Length) return float.MaxValue;

            Vector3 startPos = nodes[seg.m_startNode].m_position;
            Vector3 endPos = nodes[seg.m_endNode].m_position;
            float straightDistSqr = DistanceToSegmentSqrXZ(point, startPos, endPos);

            if (straightDistSqr > 4096f) return Mathf.Sqrt(straightDistSqr);

            Bezier3 bezier = new Bezier3
            {
                a = startPos,
                d = endPos
            };
            NetSegment.CalculateMiddlePoints(startPos, seg.m_startDirection, endPos, seg.m_endDirection, false, false, out bezier.b, out bezier.c);

            float minDistSqr = straightDistSqr;
            const int steps = 6;
            Vector3 prev = bezier.Position(0f);
            for (int i = 1; i <= steps; i++)
            {
                Vector3 cur = bezier.Position(i / (float)steps);
                float dSqr = DistanceToSegmentSqrXZ(point, prev, cur);
                if (dSqr < minDistSqr) minDistSqr = dSqr;
                prev = cur;
            }
            return Mathf.Sqrt(minDistSqr);
        }

        public static bool TryGetCurrentPathSegmentId(ref Vehicle vehicleData, out ushort segmentId)
        {
            segmentId = 0;
            uint pathId = vehicleData.m_path;
            if (pathId == 0 || !Singleton<PathManager>.exists) return false;

            PathManager pm = Singleton<PathManager>.instance;
            PathUnit[] pathUnits = pm.m_pathUnits?.m_buffer;
            if (pathUnits == null || pathId >= pathUnits.Length) return false;

            ref PathUnit unit = ref pathUnits[pathId];
            int curSlot = vehicleData.m_pathPositionIndex >> 1;
            if (curSlot < 0 || curSlot >= unit.m_positionCount) return false;

            ushort segId = unit.GetPosition(curSlot).m_segment;
            if (segId == 0) return false;

            NetSegment[] segments = NetManager.instance?.m_segments?.m_buffer;
            if (segments == null || segId >= segments.Length) return false;
            if ((segments[segId].m_flags & NetSegment.Flags.Created) == 0) return false;

            segmentId = segId;
            return true;
        }

        public static bool IsEnteredEntryTaxiwaySegment(ref Vehicle vehicleData, Vector3 currentPos, out int targetRunwayGroup, out ushort matchedSegmentId)
        {
            targetRunwayGroup = -1;
            matchedSegmentId = 0;
            if (EntryTaxiwaySegmentToRunway.Count == 0 && MappedRunways.Count == 0) return false;

            if (TryGetCurrentPathSegmentId(ref vehicleData, out ushort segId) &&
                EntryTaxiwaySegmentToRunway.TryGetValue(segId, out int rGroup) &&
                rGroup >= 0 && rGroup < MappedRunways.Count &&
                DistanceToNetSegmentXZ(segId, currentPos) <= 36f)
            {
                targetRunwayGroup = rGroup;
                matchedSegmentId = segId;
                return true;
            }

            return false;
        }

        public static void GetSegmentPoints(ushort segmentID, out Vector3 start, out Vector3 end)
        {
            start = Vector3.zero;
            end = Vector3.zero;
            NetManager nm = NetManager.instance;
            if (ReferenceEquals(nm, null) || segmentID == 0) return;
            NetSegment[] segments = nm.m_segments?.m_buffer;
            NetNode[] nodes = nm.m_nodes?.m_buffer;
            if (segments == null || nodes == null || segmentID >= segments.Length) return;

            ref NetSegment segment = ref segments[segmentID];
            if (segment.m_startNode == 0 || segment.m_startNode >= nodes.Length ||
                segment.m_endNode == 0 || segment.m_endNode >= nodes.Length) return;

            start = nodes[segment.m_startNode].m_position;
            end = nodes[segment.m_endNode].m_position;
        }

        public static bool TryProjectToCurrentPathSegment(ref Vehicle vehicleData, Vector3 position, out Vector3 projectedPosition)
        {
            projectedPosition = position;
            if (!TryGetCurrentPathSegmentId(ref vehicleData, out ushort segmentID)) return false;

            NetManager nm = NetManager.instance;
            if (ReferenceEquals(nm, null)) return false;
            NetSegment[] segments = nm.m_segments?.m_buffer;
            NetNode[] nodes = nm.m_nodes?.m_buffer;
            if (segments == null || nodes == null || segmentID >= segments.Length) return false;

            ref NetSegment segment = ref segments[segmentID];
            if (segment.m_startNode == 0 || segment.m_startNode >= nodes.Length ||
                segment.m_endNode == 0 || segment.m_endNode >= nodes.Length) return false;

            Vector3 start = nodes[segment.m_startNode].m_position;
            Vector3 end = nodes[segment.m_endNode].m_position;
            Bezier3 centerline = new Bezier3 { a = start, d = end };
            NetSegment.CalculateMiddlePoints(start, segment.m_startDirection, end, segment.m_endDirection,
                false, false, out centerline.b, out centerline.c);

            const int sampleCount = 16;
            Vector3 previous = centerline.Position(0f);
            float closestDistanceSqr = float.MaxValue;
            for (int i = 1; i <= sampleCount; i++)
            {
                Vector3 next = centerline.Position(i / (float)sampleCount);
                Vector3 span = next - previous;
                float spanSqr = span.x * span.x + span.z * span.z;
                float t = spanSqr > 0.0001f
                    ? Mathf.Clamp01(((position.x - previous.x) * span.x + (position.z - previous.z) * span.z) / spanSqr)
                    : 0f;
                Vector3 candidate = previous + span * t;
                float dx = position.x - candidate.x;
                float dz = position.z - candidate.z;
                float distanceSqr = dx * dx + dz * dz;
                if (distanceSqr < closestDistanceSqr)
                {
                    closestDistanceSqr = distanceSqr;
                    projectedPosition = candidate;
                }
                previous = next;
            }

            return closestDistanceSqr < float.MaxValue;
        }

        private static void GetSegmentVector(ushort segmentID, out Vector3 dir)
        {
            GetSegmentPoints(segmentID, out Vector3 start, out Vector3 end);
            dir = end - start;
            dir.y = 0f;
            if (dir.sqrMagnitude > 0.0001f)
            {
                dir.Normalize();
            }
            else
            {
                dir = Vector3.zero;
            }
        }

        private static bool LineIntersectionXZ(Vector3 p1, Vector3 p2, Vector3 p3, Vector3 p4, out Vector3 intersection)
        {
            intersection = Vector3.zero;
            float x1 = p1.x, z1 = p1.z, x2 = p2.x, z2 = p2.z;
            float x3 = p3.x, z3 = p3.z, x4 = p4.x, z4 = p4.z;

            float denom = (z4 - z3) * (x2 - x1) - (x4 - x3) * (z2 - z1);
            if (Mathf.Abs(denom) < 0.0001f) return false;

            float ua = ((x4 - x3) * (z1 - z3) - (z4 - z3) * (x1 - x3)) / denom;
            float ub = ((x2 - x1) * (z1 - z3) - (z2 - z1) * (x1 - x3)) / denom;

            if (ua >= 0f && ua <= 1f && ub >= 0f && ub <= 1f)
            {
                intersection.x = x1 + ua * (x2 - x1);
                intersection.z = z1 + ua * (z2 - z1);
                intersection.y = (p1.y + p3.y) * 0.5f;
                return true;
            }
            return false;
        }

        public static float DistanceToSegmentXZ(Vector3 point, Vector3 a, Vector3 b)
        {
            return Mathf.Sqrt(DistanceToSegmentSqrXZ(point, a, b));
        }

        private static float DistanceToSegmentSqrXZ(Vector3 point, Vector3 a, Vector3 b)
        {
            float px = point.x, pz = point.z;
            float ax = a.x, az = a.z;
            float vx = b.x - ax, vz = b.z - az;
            float lenSqr = vx * vx + vz * vz;
            if (lenSqr < 0.0001f)
            {
                float dx0 = px - ax, dz0 = pz - az;
                return dx0 * dx0 + dz0 * dz0;
            }
            float t = Mathf.Clamp01(((px - ax) * vx + (pz - az) * vz) / lenSqr);
            float cx = ax + vx * t;
            float cz = az + vz * t;
            float dx = px - cx, dz = pz - cz;
            return dx * dx + dz * dz;
        }

        public static void Cleanup()
        {
            HoldShortMarkers.Clear();
            HoldShortMarkerRunwayGroups.Clear();
            MappedRunways.Clear();
            MappedRunwayIntersections.Clear();
            EntryTaxiwaySegmentToRunway.Clear();
            RunwayAltitudeY = new float[0];
            ActivePlaneCount = 0;
            for (int i = 0; i < VehicleSnapshots.Length; i++)
            {
                VehicleSnapshots[i] = default;
                ActivePlaneIDs[i] = 0;
            }
        }

        public static byte GetAirportParkId(Vector3 position)
        {
            DistrictManager dm = DistrictManager.instance;
            if (ReferenceEquals(dm, null)) return 0;

            byte districtID = dm.GetPark(position);
            if (districtID == 0) return 0;

            DistrictPark[] parks = dm.m_parks?.m_buffer;
            if (parks == null || districtID >= parks.Length) return 0;

            ref DistrictPark park = ref parks[districtID];
            if ((park.m_flags & DistrictPark.Flags.Created) != 0 && park.m_parkType == DistrictPark.ParkType.Airport)
            {
                return districtID;
            }
            return 0;
        }

        public static bool IsRouteCrossingMarker(ref Vehicle vehicleData, Vector3 currentPos, Vector3 velocity, Vector3 markerPos)
        {
            const float crossRadius = 46f;
            const float crossRadiusSqr = crossRadius * crossRadius;

            uint pathId = vehicleData.m_path;
            if (pathId != 0 && Singleton<PathManager>.exists)
            {
                PathManager pathManager = Singleton<PathManager>.instance;
                PathUnit[] pathUnits = pathManager.m_pathUnits.m_buffer;
                NetSegment[] segments = NetManager.instance?.m_segments.m_buffer;
                if (pathUnits != null && segments != null)
                {
                    byte pathPosIndex = vehicleData.m_pathPositionIndex;
                    const int maxSteps = 12;
                    int steps = 0;

                    while (pathId != 0 && pathId < pathUnits.Length && steps < maxSteps)
                    {
                        ref PathUnit unit = ref pathUnits[pathId];
                        if (unit.m_positionCount == 0) break;

                        int startIdx = (steps == 0) ? (pathPosIndex >> 1) : 0;
                        int count = Math.Min((int)unit.m_positionCount, 10);
                        for (int p = startIdx; p < count; p++)
                        {
                            PathUnit.Position posInfo = unit.GetPosition(p);
                            if (posInfo.m_segment != 0 && posInfo.m_segment < segments.Length)
                            {
                                ref NetSegment seg = ref segments[posInfo.m_segment];
                                if ((seg.m_flags & NetSegment.Flags.Created) != 0)
                                {
                                    GetSegmentPoints(posInfo.m_segment, out Vector3 sStart, out Vector3 sEnd);
                                    if (DistanceToSegmentSqrXZ(markerPos, sStart, sEnd) <= crossRadiusSqr)
                                    {
                                        return true;
                                    }
                                }
                            }
                        }

                        pathId = unit.m_nextPathUnit;
                        steps++;
                    }
                }
            }

            Vector3 target0 = vehicleData.m_targetPos0;
            if (target0.sqrMagnitude > 0.01f && (target0 - markerPos).sqrMagnitude <= crossRadiusSqr)
            {
                return true;
            }

            Vector3 target1 = vehicleData.m_targetPos1;
            if (target1.sqrMagnitude > 0.01f && (target1 - markerPos).sqrMagnitude <= crossRadiusSqr)
            {
                return true;
            }

            float vx = velocity.x, vz = velocity.z;
            if ((vx * vx + vz * vz) > 0.04f && target0.sqrMagnitude > 0.01f)
            {
                float curX = currentPos.x, curZ = currentPos.z;
                float segX = target0.x - curX, segZ = target0.z - curZ;
                float lenSqr = segX * segX + segZ * segZ;
                if (lenSqr > 0.01f)
                {
                    float t = Mathf.Clamp01(((markerPos.x - curX) * segX + (markerPos.z - curZ) * segZ) / lenSqr);
                    float dx = markerPos.x - (curX + segX * t);
                    float dz = markerPos.z - (curZ + segZ * t);
                    if ((dx * dx + dz * dz) <= crossRadiusSqr)
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        public static bool GetNearestHoldShortNode(ref Vehicle vehicleData, Vector3 position, Vector3 velocity,
            out int markerIndex, out Vector3 markerPos, out float currentDist)
        {
            markerIndex = -1;
            markerPos = Vector3.zero;
            currentDist = float.MaxValue;

            float triggerDist = HoldShortConfig.EffectiveHoldShortDistance;
            float triggerDistSqr = triggerDist * triggerDist;
            float stopOffset = HoldShortConfig.EffectiveHoldShortStopOffset;
            float px = position.x, pz = position.z;

            for (int i = 0; i < HoldShortMarkers.Count; i++)
            {
                Vector3 candidateMarker = HoldShortMarkers[i];
                float dx = px - candidateMarker.x;
                float dz = pz - candidateMarker.z;
                float distSqr = dx * dx + dz * dz;
                if (distSqr > triggerDistSqr)
                {
                    float distant = Mathf.Sqrt(distSqr);
                    if (distant - stopOffset > 6.0f) continue;
                }

                float dist = Mathf.Sqrt(distSqr);
                float distToStopPoint = Mathf.Max(0f, dist - stopOffset);

                if (!(distSqr <= triggerDistSqr || distToStopPoint <= 6.0f)) continue;
                if (!IsRouteCrossingMarker(ref vehicleData, position, velocity, candidateMarker)) continue;

                markerIndex = i + 1;
                markerPos = candidateMarker;
                currentDist = dist;
                return true;
            }
            return false;
        }
    }

    // ==========================================
    // 4. SIMULATION PATCH & WAYPOINT GO-AROUND ENGINE
    // ==========================================
    public static class HoldShortPatch
    {
        private static float MaxTaxiSpeed => HoldShortConfig.EffectiveMaxTaxiSpeed;
        private static float StopAnchorSpeedThreshold => HoldShortConfig.EffectiveStopAnchorSpeedThreshold;
        private static float SmoothDecelBase => HoldShortConfig.EffectiveSmoothDecelBase;
        private static float SmoothDecelLinear => HoldShortConfig.EffectiveSmoothDecelLinear;
        private static float MaxTakeoffReservationHoldSeconds => HoldShortConfig.EffectiveMaxTakeoffReservationHoldSeconds;
        private static float PerVehicleHoldAuditIntervalSeconds => HoldShortConfig.EffectivePerVehicleHoldAuditIntervalSeconds;
        private static float MaxStuckHoldSeconds => HoldShortConfig.EffectiveMaxStuckHoldSeconds;
        private static float LandedGateStopSeconds => HoldShortConfig.EffectiveLandedGateStopSeconds;
        private static float RunwayCenterlineHalfWidth => HoldShortConfig.EffectiveRunwayCenterlineHalfWidth;
        private static float IntersectionPassRadiusMeters => HoldShortConfig.EffectiveIntersectionPassRadiusMeters;
        private static float MinRunwayTravelAlignmentDot => HoldShortConfig.EffectiveMinRunwayTravelAlignmentDot;
        private static float FinalMarkerPassBufferMeters => HoldShortConfig.EffectiveFinalMarkerPassBufferMeters;
        private static float CrossingCompletionClearDistance => HoldShortConfig.EffectiveCrossingCompletionClearDistance;
        private static float VanillaCorridorHalfWidth => HoldShortConfig.EffectiveVanillaCorridorHalfWidth;
        private static float VanillaSameOrLowerAltitudeMargin => HoldShortConfig.EffectiveVanillaSameOrLowerAltitudeMargin;
        private static float VanillaExitWaitElevationTolerance => HoldShortConfig.EffectiveVanillaExitWaitElevationTolerance;
        private static float VanillaMinCheckAgl => HoldShortConfig.EffectiveVanillaMinCheckAgl;
        private static float VanillaTriggerAglTarget => HoldShortConfig.EffectiveVanillaTriggerAglTarget;
        private static float VanillaMaxCheckAgl => HoldShortConfig.EffectiveVanillaMaxCheckAgl;
        private static float VanillaMapBoundaryLimit => HoldShortConfig.EffectiveVanillaMapBoundaryLimit;
        private static float ClimbPitchDeg => HoldShortConfig.EffectiveClimbPitchDeg;
        private static float ClimbTanPitch => Mathf.Tan(ClimbPitchDeg * Mathf.Deg2Rad);
        private static float GlideslopeAngleDeg => HoldShortConfig.EffectiveGlideslopeAngleDeg;
        private static float GlideslopeTan => Mathf.Tan(GlideslopeAngleDeg * Mathf.Deg2Rad);
        private static float MinFinalApproachDistanceMeters => HoldShortConfig.EffectiveMinFinalApproachDistanceMeters;
        private static float PatternVarianceRatio => HoldShortConfig.EffectivePatternVarianceRatio;
        private static float WaypointArrivalRadiusMeters => HoldShortConfig.EffectiveWaypointArrivalRadiusMeters;
        private static float MaxGoAroundTotalDurationSeconds => HoldShortConfig.EffectiveMaxGoAroundTotalDurationSeconds;

        private static readonly object _reservationLock = new object();
        private static readonly System.Random _patternRng = new System.Random(0x5A17C0DE);

        private enum CyclePhase { None, Takeoff, Landing }

        private enum GoAroundWaypointStage
        {
            ToWaypoint1Climbout,
            ToWaypoint2AbeamTurn,
            ToWaypoint3DownwindAbeam,
            ToWaypoint4GlideslopeFinal
        }

        private struct MarkerEpisodeState
        {
            public int EpisodeId;
            public int MarkerIndex;
            public Vector3 MarkerPos;
            public int TargetRunwayGroup;
            public bool EpisodeActive;
            public bool EpisodeCompleted;
            public bool HasEnteredRunway;
            public bool OwnsCrossingReservation;
            public bool LoggedReservationRequest;
            public bool LoggedConflictHold;
            public bool LoggedClearedToCross;
            public bool LoggedCrossingRunway;
        }

        private struct TrackedIntersection
        {
            public Vector3 Position;
            public int OtherRunway;
            public float AlongFromStart;
        }

        private struct IntersectionProgress
        {
            public int PrimaryRunway;
            public List<TrackedIntersection> Intersections;
            public HashSet<int> CrossedIndices;
        }

        private struct GoAroundState
        {
            public bool IsVanilla;
            public int AttemptNumber;
            public bool IsMaxAttemptGoAround;
            public GoAroundWaypointStage Stage;
            public GoAroundPatternType Pattern;
            public int TargetRunwayGroup;
            public Vector2 HeadingXZ;
            public Vector2 SideSignXZ;
            public float PatternWidth;
            public float ClimboutDistance;
            public float ApproachDistanceM;
            public float RunwayAltitudeY;
            public Vector3 OriginalLandingTarget;
            public Vector4 SavedTargetPos0;
            public Vector4 SavedTargetPos1;
            public Vector3 Waypoint1Pos;
            public Vector3 Waypoint2Pos;
            public Vector3 Waypoint3Pos;
            public Vector3 Waypoint4Pos;
            public float ElapsedSeconds;
        }

        private struct EpisodeLogState
        {
            public int EpisodeId;
            public HashSet<int> LoggedActionCodes;
            public HashSet<string> LoggedExactLines;
        }

        private static readonly EpisodeLogState[] _episodeLogStates = new EpisodeLogState[VehicleManager.MAX_VEHICLE_COUNT];
        private static readonly long[] _flightActionLogStateLow = new long[VehicleManager.MAX_VEHICLE_COUNT];
        private static readonly long[] _flightActionLogStateHigh = new long[VehicleManager.MAX_VEHICLE_COUNT];
        private static readonly object _episodeLogStateLock = new object();
        private static readonly object _detectedAircraftLogLock = new object();
        private static readonly HashSet<ushort> _detectedAircraftLogged = new HashSet<ushort>();
        private static readonly HashSet<ulong> _vanillaActionLogged = new HashSet<ulong>();
        private static readonly HashSet<ulong> _cycleActionLogged = new HashSet<ulong>();

        private static readonly Dictionary<ushort, int> _aircraftEpisodeSeq = new Dictionary<ushort, int>();
        private static readonly Dictionary<ushort, int> _aircraftCycleSeq = new Dictionary<ushort, int>();
        private static readonly Dictionary<ushort, CyclePhase> _aircraftCycle = new Dictionary<ushort, CyclePhase>();
        private static readonly Dictionary<ushort, int> _aircraftPrimaryRunway = new Dictionary<ushort, int>();

        private static readonly Dictionary<ushort, int> _reservedCycleSeq = new Dictionary<ushort, int>();
        private static readonly Dictionary<ushort, int> _releasedCycleSeq = new Dictionary<ushort, int>();
        private static readonly Dictionary<ushort, List<int>> _vehicleReservedGroups = new Dictionary<ushort, List<int>>();
        private static readonly Dictionary<int, ushort> _reservedRunways = new Dictionary<int, ushort>();
        private static readonly Dictionary<ushort, float> _reservationClaimTime = new Dictionary<ushort, float>();

        private static readonly Dictionary<int, ushort> _crossingHoldOwners = new Dictionary<int, ushort>();
        private static readonly Dictionary<ushort, int> _crossingHoldRunwayByOwner = new Dictionary<ushort, int>();
        private static readonly HashSet<ushort> _crossingHoldFromMarker = new HashSet<ushort>();
        private static readonly HashSet<ushort> _crossingHoldFromPrimaryRunway = new HashSet<ushort>();

        private static readonly float[] _perVehicleHoldStartRealtime = new float[VehicleManager.MAX_VEHICLE_COUNT];
        private static readonly float[] _perVehicleLastAuditRealtime = new float[VehicleManager.MAX_VEHICLE_COUNT];
        private static readonly bool[] _perVehicleHoldActive = new bool[VehicleManager.MAX_VEHICLE_COUNT];

        private static readonly Dictionary<ushort, IntersectionProgress> _intersectionProgress = new Dictionary<ushort, IntersectionProgress>();

        private static readonly Dictionary<ushort, int> _goAroundCount = new Dictionary<ushort, int>();
        private static readonly Dictionary<ushort, GoAroundState> _goingAroundPlanes = new Dictionary<ushort, GoAroundState>();

        private static readonly Dictionary<ushort, Vector3> _holdAnchors = new Dictionary<ushort, Vector3>();
        private static readonly Dictionary<ushort, Vector3> _holdStopDirections = new Dictionary<ushort, Vector3>();
        private static readonly Dictionary<ushort, Quaternion> _holdHeadings = new Dictionary<ushort, Quaternion>();
        private static readonly Dictionary<ushort, Vector3> _holdBrakePositions = new Dictionary<ushort, Vector3>();
        private static readonly Dictionary<ushort, float> _holdBrakeSpeeds = new Dictionary<ushort, float>();
        private static readonly Dictionary<ushort, Vector3> _holdBrakeStartPositions = new Dictionary<ushort, Vector3>();
        private static readonly Dictionary<ushort, float> _holdBrakeInitialSpeeds = new Dictionary<ushort, float>();
        private static readonly Dictionary<ushort, float> _holdBrakeElapsed = new Dictionary<ushort, float>();
        private static readonly HashSet<ushort> _activeStepVehicles = new HashSet<ushort>();
        private static readonly HashSet<ushort> _activelyTakingOff = new HashSet<ushort>();
        private static readonly HashSet<ushort> _departedTakeoffVehicles = new HashSet<ushort>();
        private static readonly Dictionary<ushort, int> _takeoffRunwayGroup = new Dictionary<ushort, int>();
        private static readonly Dictionary<ushort, int> _pendingTakeoffRunwayGroup = new Dictionary<ushort, int>();
        private static readonly HashSet<ushort> _landingOriginVehicles = new HashSet<ushort>();
        private static readonly HashSet<ushort> _gateOriginVehicles = new HashSet<ushort>();
        private static readonly Dictionary<ushort, float> _landedStationarySince = new Dictionary<ushort, float>();
        private static readonly HashSet<ushort> _releasedMaxGoAroundVehicles = new HashSet<ushort>();
        private static readonly Dictionary<ushort, int> _landingReservedRunway = new Dictionary<ushort, int>();
        private static readonly HashSet<ushort> _rolloutOrExitVehicles = new HashSet<ushort>();
        private static readonly Dictionary<ushort, MarkerEpisodeState> _markerEpisodes = new Dictionary<ushort, MarkerEpisodeState>();
        private static readonly HashSet<ushort> _holdingAtMarker = new HashSet<ushort>();
        private static readonly HashSet<ushort> _waitingVehicles = new HashSet<ushort>();
        private static readonly HashSet<ushort> _committedRollingVehicles = new HashSet<ushort>();
        private static readonly HashSet<ushort> _landingVehicles = new HashSet<ushort>();
        private static readonly HashSet<ushort> _holdingForTakeoff = new HashSet<ushort>();

        private static int _lastSnapshotRefreshFrame = -1;
        private static bool _hasAnyActiveHolds = false;

        private static readonly List<int> _scratchGroups = new List<int>(8);
        private static readonly List<int> _scratchReleased = new List<int>(8);
        private static readonly Queue<int> _scratchGroupQueue = new Queue<int>(8);
        private static readonly HashSet<int> _scratchGroupLookup = new HashSet<int>();
        private static readonly HashSet<ushort> _scratchHoldersToClear = new HashSet<ushort>();
        private static readonly List<int> _scratchOrphanGroups = new List<int>(8);
        private static readonly List<ushort> _scratchMarkerClearIds = new List<ushort>(16);
        private static readonly StringBuilder _runwayListBuilder = new StringBuilder(64);

        // Distinct action codes per episode
        private const int ActRequestTakeoffClearance = 1;
        private const int ActRequestLandingClearance = 2;
        private const int ActClearanceReceived = 3;
        private const int ActReservationMade = 4;
        private const int ActRunwayAction = 5;
        private const int ActReservationReleased = 6;
        private const int ActTakeoffHoldShort = 7;
        private const int ActClearanceDenied = 8;
        private const int ActGoAroundStart = 9;
        private const int ActGoAroundWp1 = 10;
        private const int ActGoAroundWp2 = 11;
        private const int ActGoAroundWp3 = 12;
        private const int ActGoAroundWp4 = 13;
        private const int ActLandingExit = 14;
        private const int ActDetectedAircraft = 15;
        private const int ActCrossingClaimed = 16;
        private const int ActCrossingReleased = 17;
        private const int ActCrossingClearedToCross = 18;
        private const int ActCrossingConflictHold = 19;
        private const int ActCrossingRequest = 20;
        private const int ActCrossingClearOfRunway = 21;
        private const int ActWheelsUp = 22;
        private const int ActAuditRelease = 23;
        private const int ActSimulationStepError = 24;
        private const int ActIntersectionBase = 32;
        private const int ActVanillaDetect = 65;
        private const int ActVanillaClear = 66;
        private const int ActVanillaConflictGoAround = 67;
        private const int ActMarkerProx = 68;
        private const int ActForcedLanding = 69;

        private static string ScopeTag(bool isVanilla) => isVanilla ? "[HoldShort] [Vanilla] " : "[HoldShort] [DLC] ";

        private static void LogOncePerEpisode(ushort vehicleID, int episodeSeq, int actionCode, bool isVanilla, bool logEnabled, string message)
        {
            if (!logEnabled || string.IsNullOrEmpty(message)) return;
            int ep = episodeSeq > 0 ? episodeSeq : EnsureEpisode(vehicleID);
            if (!MarkOnceInEpisode(vehicleID, ep, actionCode, message)) return;
            Debug.Log(ScopeTag(isVanilla) + message);
        }

        private static void LogOncePerFlightAction(ushort vehicleID, int actionCode, bool isVanilla, bool logEnabled, string message)
        {
            if (!logEnabled || string.IsNullOrEmpty(message)) return;
            if (!MarkOncePerFlightAction(vehicleID, actionCode)) return;
            Debug.Log(ScopeTag(isVanilla) + message);
        }

        private static void LogVanillaActionOnce(ushort vehicleID, int actionCode, bool logEnabled, string message)
        {
            if (!logEnabled || string.IsNullOrEmpty(message)) return;
            ulong actionKey = ((ulong)vehicleID << 48) | ((ulong)(uint)actionCode << 32);
            lock (_detectedAircraftLogLock)
            {
                if (!_vanillaActionLogged.Add(actionKey)) return;
            }
            Debug.Log(ScopeTag(true) + message);
        }

        private static void LogVanillaGoAroundActionOnce(
            ushort vehicleID, int actionCode, int attemptNumber, bool logEnabled, string message)
        {
            if (!logEnabled || string.IsNullOrEmpty(message)) return;
            ulong actionKey = ((ulong)vehicleID << 48) |
                              ((ulong)(uint)actionCode << 32) |
                              (uint)attemptNumber;
            lock (_detectedAircraftLogLock)
            {
                if (!_vanillaActionLogged.Add(actionKey)) return;
            }
            Debug.Log(ScopeTag(true) + message);
        }

        private static void LogDetectedAircraftOnce(ushort vehicleID, bool isVanilla, bool logEnabled, string message)
        {
            if (!logEnabled || string.IsNullOrEmpty(message)) return;

            lock (_detectedAircraftLogLock)
            {
                if (!_detectedAircraftLogged.Add(vehicleID)) return;
            }

            Debug.Log(ScopeTag(isVanilla) + message);
        }

        private static void LogWarningOncePerEpisode(ushort vehicleID, int episodeSeq, int actionCode, bool isVanilla, bool logEnabled, string message)
        {
            if (!logEnabled || string.IsNullOrEmpty(message)) return;
            int ep = episodeSeq > 0 ? episodeSeq : EnsureEpisode(vehicleID);
            if (!MarkOnceInEpisode(vehicleID, ep, actionCode, message)) return;
            Debug.LogWarning(ScopeTag(isVanilla) + message);
        }

        private static float NextVarianceFactor()
        {
            double u = _patternRng.NextDouble();
            return (1f - PatternVarianceRatio) + (float)(u * (2.0 * PatternVarianceRatio));
        }

        private static bool IsValidVehicleSlot(ushort vehicleID)
        {
            return vehicleID > 0 && vehicleID < _episodeLogStates.Length;
        }

        private static int GetEpisodeSeq(ushort vehicleID)
        {
            return _aircraftEpisodeSeq.TryGetValue(vehicleID, out int ep) ? ep : 0;
        }

        private static int EnsureEpisode(ushort vehicleID)
        {
            lock (_episodeLogStateLock)
            {
                int ep = GetEpisodeSeq(vehicleID);
                return ep > 0 ? ep : StartNewEpisode(vehicleID);
            }
        }

        private static int StartNewEpisode(ushort vehicleID)
        {
            lock (_episodeLogStateLock)
            {
                int next = (_aircraftEpisodeSeq.TryGetValue(vehicleID, out int ep) ? ep : 0) + 1;
                _aircraftEpisodeSeq[vehicleID] = next;
                if (IsValidVehicleSlot(vehicleID))
                {
                    _episodeLogStates[vehicleID] = new EpisodeLogState
                    {
                        EpisodeId = next,
                        LoggedActionCodes = new HashSet<int>(),
                        LoggedExactLines = new HashSet<string>()
                    };
                }
                return next;
            }
        }

        private static void ResetVehicleEpisodeLogState(ushort vehicleID)
        {
            if (IsValidVehicleSlot(vehicleID))
            {
                lock (_episodeLogStateLock)
                {
                    _episodeLogStates[vehicleID] = default;
                }
            }
        }

        private static void ResetAllEpisodeLogStates()
        {
            lock (_episodeLogStateLock)
            {
                Array.Clear(_episodeLogStates, 0, _episodeLogStates.Length);
            }
            for (int i = 0; i < _flightActionLogStateLow.Length; i++)
            {
                System.Threading.Interlocked.Exchange(ref _flightActionLogStateLow[i], 0L);
                System.Threading.Interlocked.Exchange(ref _flightActionLogStateHigh[i], 0L);
            }
        }

        private static void ResetVehicleFlightActionLogState(ushort vehicleID)
        {
            if (IsValidVehicleSlot(vehicleID))
            {
                System.Threading.Interlocked.Exchange(ref _flightActionLogStateLow[vehicleID], 0L);
                System.Threading.Interlocked.Exchange(ref _flightActionLogStateHigh[vehicleID], 0L);
            }
        }

        private static int GetCycleSeq(ushort vehicleID)
        {
            return _aircraftCycleSeq.TryGetValue(vehicleID, out int s) ? s : 0;
        }

        private static int BumpCycleSeq(ushort vehicleID)
        {
            int next = (_aircraftCycleSeq.TryGetValue(vehicleID, out int s) ? s : 0) + 1;
            _aircraftCycleSeq[vehicleID] = next;
            return next;
        }

        private static CyclePhase GetCurrentCyclePhase(ushort vehicleID)
        {
            return _aircraftCycle.TryGetValue(vehicleID, out CyclePhase phase) ? phase : CyclePhase.None;
        }

        private static bool HasReservedInCurrentCycleLocked(ushort vehicleID)
        {
            int seq = GetCycleSeq(vehicleID);
            return seq > 0 && _reservedCycleSeq.TryGetValue(vehicleID, out int rSeq) && rSeq == seq;
        }

        private static bool HasReleasedInCurrentCycleLocked(ushort vehicleID)
        {
            int seq = GetCycleSeq(vehicleID);
            return seq > 0 && _releasedCycleSeq.TryGetValue(vehicleID, out int relSeq) && relSeq == seq;
        }

        private static bool OwnsActiveCycleReservationLocked(ushort vehicleID)
        {
            return HasReservedInCurrentCycleLocked(vehicleID) && !HasReleasedInCurrentCycleLocked(vehicleID);
        }

        private static bool IsHeldForDeniedTakeoff(ushort vehicleID)
        {
            if (!_holdingForTakeoff.Contains(vehicleID)) return false;
            lock (_reservationLock)
            {
                return !OwnsActiveCycleReservationLocked(vehicleID);
            }
        }

        private static bool IsHoldingAtCrossingMarker(ushort vehicleID)
        {
            return _holdingAtMarker.Contains(vehicleID);
        }

        private static bool IsInActiveHoldState(ushort vehicleID)
        {
            return _holdAnchors.ContainsKey(vehicleID) ||
                   IsHeldForDeniedTakeoff(vehicleID) ||
                   IsHoldingAtCrossingMarker(vehicleID) ||
                   _waitingVehicles.Contains(vehicleID);
        }

        private static bool MarkOnceInEpisode(ushort vehicleID, int episodeSeq, int actionCode, string message)
        {
            if (!IsValidVehicleSlot(vehicleID)) return true;

            lock (_episodeLogStateLock)
            {
                EpisodeLogState logState = _episodeLogStates[vehicleID];
                if (logState.EpisodeId != episodeSeq || logState.LoggedActionCodes == null || logState.LoggedExactLines == null)
                {
                    logState.EpisodeId = episodeSeq;
                    logState.LoggedActionCodes = new HashSet<int>();
                    logState.LoggedExactLines = new HashSet<string>();
                }

                if (logState.LoggedActionCodes.Contains(actionCode)) return false;
                if (!string.IsNullOrEmpty(message) && logState.LoggedExactLines.Contains(message)) return false;

                logState.LoggedActionCodes.Add(actionCode);
                if (!string.IsNullOrEmpty(message)) logState.LoggedExactLines.Add(message);
                _episodeLogStates[vehicleID] = logState;
                return true;
            }
        }

        private static bool MarkOncePerFlightAction(ushort vehicleID, int actionCode)
        {
            if (!IsValidVehicleSlot(vehicleID) || actionCode < 0 || actionCode >= 128) return true;

            int bitIndex = actionCode & 63;
            long bit = 1L << bitIndex;
            long[] state = actionCode < 64 ? _flightActionLogStateLow : _flightActionLogStateHigh;
            long observed = System.Threading.Interlocked.Read(ref state[vehicleID]);
            while (true)
            {
                if ((observed & bit) != 0) return false;
                long updated = observed | bit;
                long previous = System.Threading.Interlocked.CompareExchange(ref state[vehicleID], updated, observed);
                if (previous == observed) return true;
                observed = previous;
            }
        }

        private static void LogOncePerCycle(ushort vehicleID, int actionCode, bool isVanilla, bool logEnabled, string message)
        {
            if (!logEnabled || string.IsNullOrEmpty(message)) return;
            int cycleSeq = GetCycleSeq(vehicleID);
            ulong actionKey = ((ulong)vehicleID << 48) | ((ulong)(uint)cycleSeq << 16) | (uint)actionCode;
            lock (_detectedAircraftLogLock)
            {
                if (!_cycleActionLogged.Add(actionKey)) return;
            }
            Debug.Log(ScopeTag(isVanilla) + message);
        }

        private static void LogWarningOncePerCycle(ushort vehicleID, int actionCode, bool isVanilla, bool logEnabled, string message)
        {
            if (!logEnabled || string.IsNullOrEmpty(message)) return;
            int cycleSeq = GetCycleSeq(vehicleID);
            ulong actionKey = ((ulong)vehicleID << 48) | ((ulong)(uint)cycleSeq << 16) | (uint)actionCode;
            lock (_detectedAircraftLogLock)
            {
                if (!_cycleActionLogged.Add(actionKey)) return;
            }
            Debug.LogWarning(ScopeTag(isVanilla) + message);
        }

        private static bool IsCrossingOwnerValidLocked(ushort owner)
        {
            if (owner == 0) return false;
            if (_goingAroundPlanes.ContainsKey(owner))
            {
                return false;
            }
            if (_activelyTakingOff.Contains(owner) ||
                _committedRollingVehicles.Contains(owner) ||
                _landingVehicles.Contains(owner) ||
                _rolloutOrExitVehicles.Contains(owner) ||
                _crossingHoldFromMarker.Contains(owner) ||
                _crossingHoldFromPrimaryRunway.Contains(owner))
            {
                return true;
            }
            HoldShortManager.VehicleSnapshot[] snaps = HoldShortManager.VehicleSnapshots;
            if (owner >= snaps.Length) return false;
            return snaps[owner].IsCreatedValid;
        }

        // ==========================================
        // EXCLUSIVE SINGLE-RUNWAY CROSSING RESERVATION
        // ==========================================
        private static bool TryClaimOrHoldCrossingReservation(
            ushort vehicleID, int primaryRunwayGroup, bool fromMarker, bool logEnabled, out ushort currentOwnerID)
        {
            currentOwnerID = 0;
            if (primaryRunwayGroup < 0 || primaryRunwayGroup >= HoldShortManager.MappedRunways.Count)
            {
                return true;
            }
            // Taxiing marker crossings only require this reservation when the marker is protected.
            // A takeoff or landing always reserves its primary runway crossing window, including
            // runways whose marker association is unavailable or has not been mapped.
            if (fromMarker && !HoldShortManager.RunwayHasProtectedMarkers(primaryRunwayGroup))
            {
                return true;
            }
            if (!fromMarker && !HoldShortManager.RunwayHasProtectedMarkers(primaryRunwayGroup))
            {
                ReleaseUnprotectedPrimaryCrossingReservation(vehicleID, logEnabled);
                return true;
            }

            bool newlyClaimed = false;
            int epSeq;

            lock (_reservationLock)
            {
                epSeq = EnsureEpisode(vehicleID);

                if (_crossingHoldOwners.TryGetValue(primaryRunwayGroup, out ushort owner) && owner != 0)
                {
                    if (owner == vehicleID)
                    {
                        _crossingHoldRunwayByOwner[vehicleID] = primaryRunwayGroup;
                        if (fromMarker)
                        {
                            _crossingHoldFromMarker.Add(vehicleID);
                            _crossingHoldFromPrimaryRunway.Remove(vehicleID);
                        }
                        else
                        {
                            _crossingHoldFromPrimaryRunway.Add(vehicleID);
                            _crossingHoldFromMarker.Remove(vehicleID);
                        }
                        currentOwnerID = vehicleID;
                        return true;
                    }

                    if (!IsCrossingOwnerValidLocked(owner))
                    {
                        _crossingHoldOwners.Remove(primaryRunwayGroup);
                        _crossingHoldRunwayByOwner.Remove(owner);
                        _crossingHoldFromMarker.Remove(owner);
                        _crossingHoldFromPrimaryRunway.Remove(owner);
                    }
                    else
                    {
                        currentOwnerID = owner;
                        return false;
                    }
                }

                if (_crossingHoldRunwayByOwner.TryGetValue(vehicleID, out int ownedExistingGrp) && ownedExistingGrp != primaryRunwayGroup)
                {
                    if (!fromMarker)
                    {
                        if (_crossingHoldOwners.TryGetValue(ownedExistingGrp, out ushort pOwner) && pOwner == vehicleID)
                        {
                            _crossingHoldOwners.Remove(ownedExistingGrp);
                        }
                        _crossingHoldRunwayByOwner.Remove(vehicleID);
                        _crossingHoldFromMarker.Remove(vehicleID);
                        _crossingHoldFromPrimaryRunway.Remove(vehicleID);
                    }
                    else
                    {
                        currentOwnerID = 0;
                        return false;
                    }
                }

                _crossingHoldOwners[primaryRunwayGroup] = vehicleID;
                _crossingHoldRunwayByOwner[vehicleID] = primaryRunwayGroup;
                if (fromMarker)
                {
                    _crossingHoldFromMarker.Add(vehicleID);
                    _crossingHoldFromPrimaryRunway.Remove(vehicleID);
                }
                else
                {
                    _crossingHoldFromPrimaryRunway.Add(vehicleID);
                    _crossingHoldFromMarker.Remove(vehicleID);
                }
                currentOwnerID = vehicleID;
                newlyClaimed = true;
            }

            if (newlyClaimed)
            {
                LogOncePerEpisode(vehicleID, epSeq, ActCrossingClaimed, false, logEnabled,
                    string.Format("Aircraft #{0} Claimed crossing reservation on Runway #{1}",
                        vehicleID, primaryRunwayGroup + 1));
            }

            return true;
        }

        private static void ReleaseUnprotectedPrimaryCrossingReservation(ushort vehicleID, bool logEnabled)
        {
            int ownedGroup;
            lock (_reservationLock)
            {
                if (!_crossingHoldFromPrimaryRunway.Contains(vehicleID) ||
                    !_crossingHoldRunwayByOwner.TryGetValue(vehicleID, out ownedGroup) ||
                    ownedGroup < 0 || ownedGroup >= HoldShortManager.MappedRunways.Count ||
                    HoldShortManager.RunwayHasProtectedMarkers(ownedGroup))
                {
                    return;
                }
            }

            ReleaseCrossingReservationForVehicle(
                vehicleID, "no protected hold-short markers on runway", logEnabled);
        }

        private static void ReleaseCrossingReservationForVehicle(ushort vehicleID, string reason, bool logEnabled)
        {
            int releasedGrp = -1;
            int epSeq;

            lock (_reservationLock)
            {
                epSeq = GetEpisodeSeq(vehicleID);

                if (_crossingHoldRunwayByOwner.TryGetValue(vehicleID, out int grp))
                {
                    releasedGrp = grp;
                    _crossingHoldRunwayByOwner.Remove(vehicleID);
                    if (_crossingHoldOwners.TryGetValue(grp, out ushort owner) && owner == vehicleID)
                    {
                        _crossingHoldOwners.Remove(grp);
                    }
                }

                if (releasedGrp < 0)
                {
                    foreach (KeyValuePair<int, ushort> kvp in _crossingHoldOwners)
                    {
                        if (kvp.Value == vehicleID)
                        {
                            releasedGrp = kvp.Key;
                            break;
                        }
                    }
                    if (releasedGrp >= 0)
                    {
                        _crossingHoldOwners.Remove(releasedGrp);
                    }
                }

                _crossingHoldFromMarker.Remove(vehicleID);
                _crossingHoldFromPrimaryRunway.Remove(vehicleID);
            }

            if (releasedGrp >= 0 && logEnabled && epSeq > 0)
            {
                LogOncePerEpisode(vehicleID, epSeq, ActCrossingReleased, false, true,
                    string.Format("Aircraft #{0} Released crossing reservation on Runway #{1} ({2})",
                        vehicleID, releasedGrp + 1, string.IsNullOrEmpty(reason) ? "cleared" : reason));
            }
        }

        private static bool HasTaxiingAircraftCrossedAndClearedRunway(int runwayGroup, Vector3 livePos, Vector3 markerPos, bool hasEnteredRunway)
        {
            if (!hasEnteredRunway) return false;
            if (runwayGroup < 0 || runwayGroup >= HoldShortManager.MappedRunways.Count)
            {
                return (livePos - markerPos).sqrMagnitude >= CrossingCompletionClearDistance * CrossingCompletionClearDistance;
            }

            RunwayGroupInfo rInfo = HoldShortManager.MappedRunways[runwayGroup];
            float distFromMarkerSqr = (livePos - markerPos).sqrMagnitude;
            int nearestGrp = HoldShortManager.FindNearestRunwayGroup(livePos, RunwayCenterlineHalfWidth + 6f);

            float alongFromStart = (livePos.x - rInfo.ApproachStartXZ.x) * rInfo.TravelDirXZ.x +
                                   (livePos.z - rInfo.ApproachStartXZ.y) * rInfo.TravelDirXZ.y;
            float markerAlong = (markerPos.x - rInfo.ApproachStartXZ.x) * rInfo.TravelDirXZ.x +
                                (markerPos.z - rInfo.ApproachStartXZ.y) * rInfo.TravelDirXZ.y;
            float perpDist = Mathf.Abs((livePos.x - rInfo.ApproachStartXZ.x) * (-rInfo.TravelDirXZ.y) +
                                       (livePos.z - rInfo.ApproachStartXZ.y) * rInfo.TravelDirXZ.x);

            return distFromMarkerSqr >= CrossingCompletionClearDistance * CrossingCompletionClearDistance &&
                   nearestGrp != runwayGroup &&
                   (perpDist > RunwayCenterlineHalfWidth + 10f || alongFromStart > markerAlong + RunwayCenterlineHalfWidth + 10f);
        }

        private static void CompleteMarkerCrossingEpisode(ushort vehicleID, int runwayGroup, int episodeId, bool logEnabled)
        {
            LogOncePerEpisode(vehicleID, episodeId, ActCrossingClearOfRunway, false, logEnabled,
                string.Format("Aircraft #{0} Clear of runway #{1}", vehicleID, runwayGroup + 1));
            ReleaseCrossingReservationForVehicle(vehicleID, "crossed runway", logEnabled);
            _markerEpisodes.Remove(vehicleID);
            HandBackToGameAI(vehicleID);
        }

        private static void EvaluateCrossingReservationRelease(
            ushort vehicleID, Vector3 livePos,
            bool hasTakingOffFlag, bool hasLandingFlag, bool wasInLandingCycle, bool logEnabled)
        {
            int ownedGrp;
            bool isFromMarker;
            lock (_reservationLock)
            {
                if (!_crossingHoldRunwayByOwner.TryGetValue(vehicleID, out ownedGrp) || ownedGrp < 0)
                {
                    return;
                }
                isFromMarker = _crossingHoldFromMarker.Contains(vehicleID);
            }

            if (ownedGrp >= HoldShortManager.MappedRunways.Count)
            {
                ReleaseCrossingReservationForVehicle(vehicleID, "invalid mapped runway", logEnabled);
                return;
            }

            if (isFromMarker)
            {
                if (_markerEpisodes.TryGetValue(vehicleID, out MarkerEpisodeState ep))
                {
                    if (HasTaxiingAircraftCrossedAndClearedRunway(ownedGrp, livePos, ep.MarkerPos, ep.HasEnteredRunway))
                    {
                        CompleteMarkerCrossingEpisode(vehicleID, ownedGrp, ep.EpisodeId, logEnabled);
                    }
                }
                else
                {
                    ReleaseCrossingReservationForVehicle(vehicleID, "marker episode ended", false);
                }
                return;
            }

            if (HoldShortManager.HasPassedFinalMarkerAlongRunway(ownedGrp, livePos, FinalMarkerPassBufferMeters))
            {
                ReleaseCrossingReservationForVehicle(vehicleID,
                    string.Format("passed final hold-short marker on Runway #{0}", ownedGrp + 1),
                    logEnabled);
                return;
            }

            if (hasTakingOffFlag && _activelyTakingOff.Contains(vehicleID))
            {
                ReleaseCrossingReservationForVehicle(vehicleID, "wheels up (taking off flag set)", logEnabled);
            }
            else if (wasInLandingCycle && !hasLandingFlag)
            {
                ReleaseCrossingReservationForVehicle(vehicleID, "landing flag cleared", logEnabled);
            }
        }

        private static void StampVehicleHoldStart(ushort vehicleID, float nowRealtime)
        {
            if (vehicleID == 0 || vehicleID >= _perVehicleHoldActive.Length) return;
            if (!_perVehicleHoldActive[vehicleID])
            {
                _perVehicleHoldActive[vehicleID] = true;
                _perVehicleHoldStartRealtime[vehicleID] = nowRealtime;
                _perVehicleLastAuditRealtime[vehicleID] = nowRealtime;
            }
        }

        private static void ClearVehicleHoldTimer(ushort vehicleID)
        {
            if (vehicleID == 0 || vehicleID >= _perVehicleHoldActive.Length) return;
            _perVehicleHoldActive[vehicleID] = false;
            _perVehicleHoldStartRealtime[vehicleID] = 0f;
            _perVehicleLastAuditRealtime[vehicleID] = 0f;
        }

        private static void ResetAllVehicleHoldTimers()
        {
            Array.Clear(_perVehicleHoldActive, 0, _perVehicleHoldActive.Length);
            Array.Clear(_perVehicleHoldStartRealtime, 0, _perVehicleHoldStartRealtime.Length);
            Array.Clear(_perVehicleLastAuditRealtime, 0, _perVehicleLastAuditRealtime.Length);
        }

        private static bool EvaluatePerVehicleHoldAudit(ushort vehicleID, float nowRealtime, bool logEnabled)
        {
            if (vehicleID == 0 || vehicleID >= _perVehicleHoldActive.Length) return false;
            if (!_perVehicleHoldActive[vehicleID]) return false;

            if ((nowRealtime - _perVehicleLastAuditRealtime[vehicleID]) < PerVehicleHoldAuditIntervalSeconds)
            {
                return false;
            }
            _perVehicleLastAuditRealtime[vehicleID] = nowRealtime;

            float holdAgeSeconds = nowRealtime - _perVehicleHoldStartRealtime[vehicleID];
            if (holdAgeSeconds < MaxStuckHoldSeconds)
            {
                return false;
            }

            int epSeq = GetEpisodeSeq(vehicleID);
            LogOncePerEpisode(vehicleID, epSeq, ActAuditRelease, false, logEnabled,
                string.Format("Aircraft #{0} {1:F0}s hold audit releasing stuck hold", vehicleID, holdAgeSeconds));

            ScrubAircraftFromMod(vehicleID);
            return true;
        }

        public static bool IsGoingAround(ushort vehicleID) => _goingAroundPlanes.ContainsKey(vehicleID);

        public static bool IsAircraftInStationaryHold(ushort vehicleID) =>
            _holdAnchors.ContainsKey(vehicleID) && IsInActiveHoldState(vehicleID);

        public static bool IsWithinPlayableMapBounds(float x, float z)
        {
            return Mathf.Abs(x) <= VanillaMapBoundaryLimit && Mathf.Abs(z) <= VanillaMapBoundaryLimit;
        }

        private static bool TryGetLandingTargetPoint(ref Vehicle vehicleData, out Vector3 targetPos)
        {
            Vector4 t0 = vehicleData.m_targetPos0;
            if ((t0.x * t0.x + t0.y * t0.y + t0.z * t0.z) > 0.01f)
            {
                targetPos = new Vector3(t0.x, t0.y, t0.z);
                return true;
            }
            Vector4 t1 = vehicleData.m_targetPos1;
            if ((t1.x * t1.x + t1.y * t1.y + t1.z * t1.z) > 0.01f)
            {
                targetPos = new Vector3(t1.x, t1.y, t1.z);
                return true;
            }
            targetPos = Vector3.zero;
            return false;
        }

        private static int ResolveLandingRunwayGroup(ref Vehicle vehicleData, Vector3 livePos, int runwayGroupOnPos)
        {
            if (runwayGroupOnPos >= 0) return runwayGroupOnPos;

            int nearGroup = HoldShortManager.FindNearestRunwayGroup(livePos, 600f);
            if (nearGroup >= 0) return nearGroup;

            if (TryGetLandingTargetPoint(ref vehicleData, out Vector3 targetPos))
            {
                int targetGroup = HoldShortManager.FindNearestRunwayGroup(targetPos, 350f);
                if (targetGroup >= 0) return targetGroup;
            }

            return -1;
        }

        public static AircraftOriginKind ClassifyAircraftOrigin(
            ushort vehicleID, ref Vehicle vehicleData, Vector3 pos,
            bool hasLandingFlag, bool hasTakingOffFlag, bool hasFlyingFlag, bool isGoingAround)
        {
            if (isGoingAround)
            {
                bool isVanillaGoAround = _goingAroundPlanes.TryGetValue(vehicleID, out GoAroundState ga) && ga.IsVanilla;
                if (!isVanillaGoAround)
                {
                    _landingOriginVehicles.Add(vehicleID);
                }
                return isVanillaGoAround ? AircraftOriginKind.Vanilla : AircraftOriginKind.Dlc;
            }

            if (!IsWithinPlayableMapBounds(pos.x, pos.z))
            {
                return AircraftOriginKind.Ignored;
            }

            bool posInDlc = HoldShortManager.GetAirportParkId(pos) != 0;
            if (_landingOriginVehicles.Contains(vehicleID) || _gateOriginVehicles.Contains(vehicleID))
            {
                return AircraftOriginKind.Dlc;
            }

            bool target0Valid = HasNonZeroTargetXYZ(vehicleData.m_targetPos0);
            bool target1Valid = HasNonZeroTargetXYZ(vehicleData.m_targetPos1);
            bool targetInDlc = (target0Valid && HoldShortManager.GetAirportParkId(
                new Vector3(vehicleData.m_targetPos0.x, vehicleData.m_targetPos0.y, vehicleData.m_targetPos0.z)) != 0) ||
                (target1Valid && HoldShortManager.GetAirportParkId(
                new Vector3(vehicleData.m_targetPos1.x, vehicleData.m_targetPos1.y, vehicleData.m_targetPos1.z)) != 0);

            if (targetInDlc)
            {
                if (hasLandingFlag && !hasTakingOffFlag)
                {
                    _landingOriginVehicles.Add(vehicleID);
                }
                return AircraftOriginKind.Dlc;
            }

            if (posInDlc && !hasLandingFlag && !hasTakingOffFlag && !hasFlyingFlag)
            {
                _gateOriginVehicles.Add(vehicleID);
                return AircraftOriginKind.Dlc;
            }

            if (HasActiveReservation(vehicleID) ||
                IsAircraftInStationaryHold(vehicleID) ||
                _activelyTakingOff.Contains(vehicleID) ||
                _committedRollingVehicles.Contains(vehicleID) ||
                _rolloutOrExitVehicles.Contains(vehicleID) ||
                _landingVehicles.Contains(vehicleID))
            {
                return AircraftOriginKind.Dlc;
            }

            bool targetInPlayableArea = (target0Valid && IsWithinPlayableMapBounds(vehicleData.m_targetPos0.x, vehicleData.m_targetPos0.z)) ||
                                        (target1Valid && IsWithinPlayableMapBounds(vehicleData.m_targetPos1.x, vehicleData.m_targetPos1.z));
            if (targetInPlayableArea || hasLandingFlag)
            {
                return AircraftOriginKind.Vanilla;
            }

            if (!hasTakingOffFlag && !hasFlyingFlag)
            {
                return AircraftOriginKind.Vanilla;
            }

            return AircraftOriginKind.Ignored;
        }

        private static void RefreshActiveHoldFlag()
        {
            _hasAnyActiveHolds = _holdAnchors.Count > 0 ||
                                 _waitingVehicles.Count > 0 ||
                                 _holdingForTakeoff.Count > 0 ||
                                 _holdingAtMarker.Count > 0;
        }

        private static bool HasNonZeroTargetXYZ(Vector4 t)
        {
            return (t.x * t.x + t.y * t.y + t.z * t.z) > 0.01f;
        }

        private static bool HasNonZeroTargetXYZ(Vector3 v)
        {
            return v.sqrMagnitude > 0.01f;
        }

        public static void ClearMarkerHoldsOnly()
        {
            if (_holdingAtMarker.Count == 0)
            {
                RefreshActiveHoldFlag();
                return;
            }

            _scratchMarkerClearIds.Clear();
            foreach (ushort id in _holdingAtMarker) _scratchMarkerClearIds.Add(id);

            for (int i = 0; i < _scratchMarkerClearIds.Count; i++)
            {
                ushort id = _scratchMarkerClearIds[i];
                HandBackToGameAI(id);
                if (_markerEpisodes.TryGetValue(id, out MarkerEpisodeState ep) && ep.OwnsCrossingReservation)
                {
                    ReleaseCrossingReservationForVehicle(id, "hold-short option disabled", false);
                }
                _markerEpisodes.Remove(id);
            }
            _scratchMarkerClearIds.Clear();
            RefreshActiveHoldFlag();
        }

        public static bool HasActiveReservation(ushort vehicleID)
        {
            lock (_reservationLock)
            {
                if (!OwnsActiveCycleReservationLocked(vehicleID))
                    return false;
                if (_vehicleReservedGroups.TryGetValue(vehicleID, out List<int> groups) && groups.Count > 0)
                    return true;
                for (int g = 0; g < HoldShortManager.MappedRunways.Count; g++)
                {
                    if (_reservedRunways.TryGetValue(g, out ushort holder) && holder == vehicleID)
                        return true;
                }
                return false;
            }
        }

        private static void StopTrackingAfterWheelsUp(ushort vehicleID)
        {
            _landingOriginVehicles.Remove(vehicleID);
            _gateOriginVehicles.Remove(vehicleID);
            _landedStationarySince.Remove(vehicleID);
        }

        public static void ResetDiagnostics()
        {
            lock (_reservationLock)
            {
                _aircraftCycle.Clear();
                _aircraftEpisodeSeq.Clear();
                _aircraftCycleSeq.Clear();
                _aircraftPrimaryRunway.Clear();
                _reservedCycleSeq.Clear();
                _releasedCycleSeq.Clear();
                _vehicleReservedGroups.Clear();
                _reservedRunways.Clear();
                _reservationClaimTime.Clear();
                _crossingHoldOwners.Clear();
                _crossingHoldRunwayByOwner.Clear();
                _crossingHoldFromMarker.Clear();
                _crossingHoldFromPrimaryRunway.Clear();
                _intersectionProgress.Clear();
                _goAroundCount.Clear();
            }

            ResetAllEpisodeLogStates();
            lock (_detectedAircraftLogLock)
            {
                _detectedAircraftLogged.Clear();
                _vanillaActionLogged.Clear();
                _cycleActionLogged.Clear();
            }
            ResetAllVehicleHoldTimers();
            _holdAnchors.Clear();
            _holdStopDirections.Clear();
            _holdHeadings.Clear();
            _holdBrakePositions.Clear();
            _holdBrakeSpeeds.Clear();
            _holdBrakeStartPositions.Clear();
            _holdBrakeInitialSpeeds.Clear();
            _holdBrakeElapsed.Clear();
            _activeStepVehicles.Clear();
            _activelyTakingOff.Clear();
            _departedTakeoffVehicles.Clear();
            _takeoffRunwayGroup.Clear();
            _pendingTakeoffRunwayGroup.Clear();
            _landingOriginVehicles.Clear();
            _gateOriginVehicles.Clear();
            _landedStationarySince.Clear();
            _releasedMaxGoAroundVehicles.Clear();
            _landingReservedRunway.Clear();
            _rolloutOrExitVehicles.Clear();
            _markerEpisodes.Clear();
            _holdingAtMarker.Clear();
            _waitingVehicles.Clear();
            _committedRollingVehicles.Clear();
            _landingVehicles.Clear();
            _holdingForTakeoff.Clear();
            _goingAroundPlanes.Clear();
            _lastSnapshotRefreshFrame = -1;
            _hasAnyActiveHolds = false;
        }

        private static void PrepareFreshCycleState(ushort vehicleID, CyclePhase newPhase, int primaryRunway)
        {
            bool resetFlightActionLogs = false;
            lock (_reservationLock)
            {
                resetFlightActionLogs = newPhase == CyclePhase.None &&
                                        _aircraftCycle.TryGetValue(vehicleID, out CyclePhase previousPhase) &&
                                        previousPhase != CyclePhase.None;
                _activelyTakingOff.Remove(vehicleID);
                _takeoffRunwayGroup.Remove(vehicleID);
                _pendingTakeoffRunwayGroup.Remove(vehicleID);
                _landingOriginVehicles.Remove(vehicleID);
                _gateOriginVehicles.Remove(vehicleID);
                _landedStationarySince.Remove(vehicleID);
                _releasedMaxGoAroundVehicles.Remove(vehicleID);
                _landingReservedRunway.Remove(vehicleID);
                _reservationClaimTime.Remove(vehicleID);
                _intersectionProgress.Remove(vehicleID);
                _reservedCycleSeq.Remove(vehicleID);
                _releasedCycleSeq.Remove(vehicleID);
                _vehicleReservedGroups.Remove(vehicleID);
                _aircraftCycle[vehicleID] = newPhase;
                if (primaryRunway >= 0)
                {
                    _aircraftPrimaryRunway[vehicleID] = primaryRunway;
                }
                if (newPhase != CyclePhase.None)
                {
                    BumpCycleSeq(vehicleID);
                    StartNewEpisode(vehicleID);
                }
                if (resetFlightActionLogs)
                {
                    ResetVehicleFlightActionLogState(vehicleID);
                }
            }

            _committedRollingVehicles.Remove(vehicleID);
            _departedTakeoffVehicles.Remove(vehicleID);
            _landingVehicles.Remove(vehicleID);
            _rolloutOrExitVehicles.Remove(vehicleID);
        }

        private static bool IsAlignedWithRunwayTravelDir(
            ushort vehicleID, ref Vehicle vehicleData, ref Vehicle.Frame frameData, int runwayGroup)
        {
            if (runwayGroup < 0 || runwayGroup >= HoldShortManager.MappedRunways.Count) return false;
            RunwayGroupInfo rInfo = HoldShortManager.MappedRunways[runwayGroup];
            float dLenSqr = rInfo.TravelDirXZ.x * rInfo.TravelDirXZ.x + rInfo.TravelDirXZ.y * rInfo.TravelDirXZ.y;
            if (dLenSqr < 0.0001f) return true;

            float invD = 1f / Mathf.Sqrt(dLenSqr);
            float rDirX = rInfo.TravelDirXZ.x * invD;
            float rDirZ = rInfo.TravelDirXZ.y * invD;

            float vx = frameData.m_velocity.x, vz = frameData.m_velocity.z;
            float vLenSqr = vx * vx + vz * vz;
            float hx, hz;
            if (vLenSqr > 1.0f)
            {
                float invV = 1f / Mathf.Sqrt(vLenSqr);
                hx = vx * invV;
                hz = vz * invV;
            }
            else
            {
                Vector3 fwd = frameData.m_rotation * Vector3.forward;
                float fLenSqr = fwd.x * fwd.x + fwd.z * fwd.z;
                if (fLenSqr <= 0.0001f) return false;
                float invF = 1f / Mathf.Sqrt(fLenSqr);
                hx = fwd.x * invF;
                hz = fwd.z * invF;
            }

            float dot = hx * rDirX + hz * rDirZ;
            if (dot >= MinRunwayTravelAlignmentDot) return true;

            bool activeLandingOrCommitted = _landingVehicles.Contains(vehicleID) ||
                                            _rolloutOrExitVehicles.Contains(vehicleID) ||
                                            _committedRollingVehicles.Contains(vehicleID) ||
                                            (vehicleData.m_flags & Vehicle.Flags.Landing) != 0;
            return activeLandingOrCommitted && dot >= -MinRunwayTravelAlignmentDot;
        }

        private static int ResolveDirectionalRunwayGroup(
            ushort vehicleID, ref Vehicle vehicleData, ref Vehicle.Frame frameData,
            Vector3 pos, float maxDistanceXZ, bool hasLandingFlag, bool hasTakingOffFlag, CyclePhase currentPhase)
        {
            int grp = FindRunwayGroupForPosition(pos, maxDistanceXZ);
            if (grp < 0) return -1;

            bool isCrossingEpisode = _markerEpisodes.TryGetValue(vehicleID, out MarkerEpisodeState ep) &&
                                     ep.EpisodeActive && !ep.EpisodeCompleted && !_holdingAtMarker.Contains(vehicleID);

            bool isLandingOrTakeoffContext = hasLandingFlag ||
                                             hasTakingOffFlag ||
                                             currentPhase == CyclePhase.Landing ||
                                             currentPhase == CyclePhase.Takeoff ||
                                             _activelyTakingOff.Contains(vehicleID) ||
                                             _committedRollingVehicles.Contains(vehicleID) ||
                                             _landingVehicles.Contains(vehicleID) ||
                                             _rolloutOrExitVehicles.Contains(vehicleID) ||
                                             (!isCrossingEpisode && !_departedTakeoffVehicles.Contains(vehicleID));

            if (!isLandingOrTakeoffContext)
            {
                return -1;
            }

            if (!IsAlignedWithRunwayTravelDir(vehicleID, ref vehicleData, ref frameData, grp))
            {
                return -1;
            }

            return grp;
        }

        private static void ClearAllHoldsForAircraft(ushort vehicleID)
        {
            _holdAnchors.Remove(vehicleID);
            _holdStopDirections.Remove(vehicleID);
            _holdHeadings.Remove(vehicleID);
            _holdBrakePositions.Remove(vehicleID);
            _holdBrakeSpeeds.Remove(vehicleID);
            _holdBrakeStartPositions.Remove(vehicleID);
            _holdBrakeInitialSpeeds.Remove(vehicleID);
            _holdBrakeElapsed.Remove(vehicleID);
            _holdingAtMarker.Remove(vehicleID);
            _waitingVehicles.Remove(vehicleID);
            _holdingForTakeoff.Remove(vehicleID);
            ClearVehicleHoldTimer(vehicleID);
            RefreshActiveHoldFlag();
        }

        private static int ResolveTrackedPrimaryRunway(ushort vehicleID, Vector3 currentPos)
        {
            if (_aircraftPrimaryRunway.TryGetValue(vehicleID, out int pr) && pr >= 0) return pr;
            if (_takeoffRunwayGroup.TryGetValue(vehicleID, out int tr) && tr >= 0) return tr;
            if (_landingReservedRunway.TryGetValue(vehicleID, out int lr) && lr >= 0) return lr;
            return FindRunwayGroupForPosition(currentPos, RunwayCenterlineHalfWidth + 14f);
        }

        private static void InitializeIntersectionTracking(ushort vehicleID, int primaryRunway)
        {
            if (primaryRunway < 0 || primaryRunway >= HoldShortManager.MappedRunways.Count) return;
            if (_departedTakeoffVehicles.Contains(vehicleID)) return;

            List<TrackedIntersection> pts = new List<TrackedIntersection>();
            RunwayGroupInfo rInfo = HoldShortManager.MappedRunways[primaryRunway];
            Vector2 dirXZ = rInfo.TravelDirXZ.sqrMagnitude > 0.0001f ? rInfo.TravelDirXZ.normalized : Vector2.zero;

            for (int i = 0; i < HoldShortManager.MappedRunwayIntersections.Count; i++)
            {
                RunwayIntersection inter = HoldShortManager.MappedRunwayIntersections[i];
                int other = -1;
                if (inter.RunwayA == primaryRunway) other = inter.RunwayB;
                else if (inter.RunwayB == primaryRunway) other = inter.RunwayA;
                else continue;

                float along = dirXZ.sqrMagnitude > 0.0001f
                    ? ((inter.Position.x - rInfo.ApproachStartXZ.x) * dirXZ.x + (inter.Position.z - rInfo.ApproachStartXZ.y) * dirXZ.y)
                    : 0f;

                pts.Add(new TrackedIntersection
                {
                    Position = inter.Position,
                    OtherRunway = other,
                    AlongFromStart = along
                });
            }

            if (pts.Count > 1)
            {
                pts.Sort((a, b) => a.AlongFromStart.CompareTo(b.AlongFromStart));
            }

            _intersectionProgress[vehicleID] = new IntersectionProgress
            {
                PrimaryRunway = primaryRunway,
                Intersections = pts,
                CrossedIndices = new HashSet<int>()
            };
        }

        private static bool EvaluatePassedFinalIntersection(ushort vehicleID, Vector3 currentPos, Vector3 velocity, out int primaryRunwayOut)
        {
            primaryRunwayOut = -1;
            if (!_intersectionProgress.TryGetValue(vehicleID, out IntersectionProgress prog)) return false;
            int totalIntersections = prog.Intersections != null ? prog.Intersections.Count : 0;
            if (totalIntersections == 0) return false;

            int primaryRunway = prog.PrimaryRunway;
            primaryRunwayOut = primaryRunway;
            Vector2 curXZ = new Vector2(currentPos.x, currentPos.z);
            RunwayGroupInfo rInfo = (primaryRunway >= 0 && primaryRunway < HoldShortManager.MappedRunways.Count)
                ? HoldShortManager.MappedRunways[primaryRunway]
                : default;
            Vector2 dirXZ = rInfo.TravelDirXZ.sqrMagnitude > 0.0001f ? rInfo.TravelDirXZ.normalized : Vector2.zero;
            int epSeq = EnsureEpisode(vehicleID);

            float vLenSqr = velocity.x * velocity.x + velocity.z * velocity.z;
            bool movingForwardAlongRunway = true;
            if (dirXZ.sqrMagnitude > 0.0001f && vLenSqr > 0.25f)
            {
                float invV = 1f / Mathf.Sqrt(vLenSqr);
                float velDot = (velocity.x * invV) * dirXZ.x + (velocity.z * invV) * dirXZ.y;
                movingForwardAlongRunway = velDot >= -0.25f;
            }

            bool passedFinal = false;
            float halfWidth = IntersectionPassRadiusMeters;

            for (int i = 0; i < totalIntersections; i++)
            {
                TrackedIntersection tracked = prog.Intersections[i];
                Vector2 interXZ = new Vector2(tracked.Position.x, tracked.Position.z);
                float dx = curXZ.x - interXZ.x;
                float dz = curXZ.y - interXZ.y;
                float distSqr = dx * dx + dz * dz;
                bool reached = distSqr <= halfWidth * halfWidth;

                if (reached && prog.CrossedIndices.Add(i))
                {
                    LogOncePerEpisode(vehicleID, epSeq, ActIntersectionBase + (i & 0x1F), false,
                        HoldShortConfig.Instance.EnableDebugLogging,
                        string.Format("Aircraft #{0} Crossing through intersection of Runways #{1} and #{2}",
                            vehicleID, primaryRunway + 1, tracked.OtherRunway + 1));

                    if (i == totalIntersections - 1)
                    {
                        passedFinal = true;
                    }
                }

                float alongPast = dirXZ.sqrMagnitude > 0.0001f
                    ? dx * dirXZ.x + dz * dirXZ.y
                    : 0f;
                float perpendicularFromIntersection = Mathf.Abs(-dx * dirXZ.y + dz * dirXZ.x);
                bool clearedIntersectionAlongRunway = movingForwardAlongRunway &&
                                                      alongPast > halfWidth * 0.25f;
                bool clearedIntersectionLaterally = distSqr > halfWidth * halfWidth &&
                                                    perpendicularFromIntersection > RunwayCenterlineHalfWidth + 12f;
                if (i == totalIntersections - 1 && prog.CrossedIndices.Contains(i) &&
                    (clearedIntersectionAlongRunway || clearedIntersectionLaterally))
                {
                    passedFinal = true;
                }
            }

            return passedFinal;
        }

        private static bool EvaluatePassedMidpointOnSingleRunway(ushort vehicleID, Vector3 currentPos, out int singleRunwayGroup)
        {
            singleRunwayGroup = -1;
            int grp = ResolveTrackedPrimaryRunway(vehicleID, currentPos);

            if (grp < 0 || grp >= HoldShortManager.MappedRunways.Count) return false;
            RunwayGroupInfo rInfo = HoldShortManager.MappedRunways[grp];
            if (rInfo.HasIntersection) return false;

            if (!HoldShortManager.HasPassedRunwayMidpoint(grp, currentPos)) return false;

            float perpDist = Mathf.Abs((currentPos.x - rInfo.MidpointXZ.x) * (-rInfo.TravelDirXZ.y) +
                                       (currentPos.z - rInfo.MidpointXZ.y) * rInfo.TravelDirXZ.x);
            if (perpDist > RunwayCenterlineHalfWidth + 16f) return false;

            singleRunwayGroup = grp;
            return true;
        }

        private static void BeginCycle(ushort vehicleID, CyclePhase newPhase, int primaryRunway)
        {
            if (newPhase == CyclePhase.Takeoff &&
                (_rolloutOrExitVehicles.Contains(vehicleID) || _landingVehicles.Contains(vehicleID)))
            {
                return;
            }

            lock (_reservationLock)
            {
                CyclePhase curPhase = _aircraftCycle.TryGetValue(vehicleID, out CyclePhase cp) ? cp : CyclePhase.None;
                bool alreadyDoneInCycle = HasReleasedInCurrentCycleLocked(vehicleID) ||
                                           (HasReservedInCurrentCycleLocked(vehicleID) && _departedTakeoffVehicles.Contains(vehicleID));
                if (alreadyDoneInCycle)
                {
                    PrepareFreshCycleState(vehicleID, newPhase, primaryRunway);
                    if (newPhase == CyclePhase.Landing && curPhase == CyclePhase.Takeoff)
                    {
                        ResetVehicleFlightActionLogState(vehicleID);
                    }
                    return;
                }


                bool phaseChanged = curPhase != newPhase;
                bool runwayChanged = primaryRunway >= 0 &&
                                     _aircraftPrimaryRunway.TryGetValue(vehicleID, out int curRunway) &&
                                     curRunway != primaryRunway &&
                                     !_committedRollingVehicles.Contains(vehicleID) &&
                                     !HasReservedInCurrentCycleLocked(vehicleID);

                if (primaryRunway >= 0)
                {
                    _aircraftPrimaryRunway[vehicleID] = primaryRunway;
                }

                if (!phaseChanged && !runwayChanged) return;

                _aircraftCycle[vehicleID] = newPhase;
                if (GetCycleSeq(vehicleID) == 0 || curPhase == CyclePhase.None || phaseChanged)
                {
                    BumpCycleSeq(vehicleID);
                }
                if (GetEpisodeSeq(vehicleID) == 0 || curPhase == CyclePhase.None || phaseChanged)
                {
                    StartNewEpisode(vehicleID);
                }
                _intersectionProgress.Remove(vehicleID);
                if (phaseChanged && newPhase == CyclePhase.Landing && curPhase == CyclePhase.Takeoff)
                {
                    ResetVehicleFlightActionLogState(vehicleID);
                }
            }
        }

        private static bool IsTargetPlaneAI(VehicleAI ai) => !ReferenceEquals(ai, null) && ((ai is PassengerPlaneAI) || (ai is CargoPlaneAI));

        private static string GetAircraftCategoryLabel(VehicleAI ai) => (ai is CargoPlaneAI) ? "Cargo Plane" : "Passenger Plane";

        private static bool CanProcessGroundOrRollout(Vehicle.Flags flags) =>
            (flags & Vehicle.Flags.Created) != 0 && (flags & Vehicle.Flags.Deleted) == 0;

        private static string FormatRunwayGroupList(List<int> groups)
        {
            if (groups == null || groups.Count == 0) return "Runway #?";
            string primary = groups[0] >= 0 ? string.Format("Runway #{0}", groups[0] + 1) : "Runway #?";
            if (groups.Count == 1) return primary;

            _runwayListBuilder.Length = 0;
            int added = 0;
            for (int i = 1; i < groups.Count; i++)
            {
                if (groups[i] >= 0)
                {
                    if (added > 0) _runwayListBuilder.Append(", ");
                    _runwayListBuilder.Append("Runway #").Append(groups[i] + 1);
                    added++;
                }
            }
            if (added == 0) return primary;

            _runwayListBuilder.Insert(0, ", (");
            _runwayListBuilder.Insert(0, primary);
            _runwayListBuilder.Append(')');
            return _runwayListBuilder.ToString();
        }

        private static void PopulateRunwayAndCrossingGroups(int primaryGroup, List<int> target)
        {
            target.Clear();
            if (primaryGroup < 0 || primaryGroup >= HoldShortManager.MappedRunways.Count) return;

            _scratchGroupQueue.Clear();
            target.Add(primaryGroup);
            _scratchGroupQueue.Enqueue(primaryGroup);

            while (_scratchGroupQueue.Count > 0)
            {
                int currentGroup = _scratchGroupQueue.Dequeue();
                for (int i = 0; i < HoldShortManager.MappedRunwayIntersections.Count; i++)
                {
                    RunwayIntersection inter = HoldShortManager.MappedRunwayIntersections[i];
                    int crossGroup = inter.RunwayA == currentGroup ? inter.RunwayB : (inter.RunwayB == currentGroup ? inter.RunwayA : -1);
                    if (crossGroup >= 0 && crossGroup < HoldShortManager.MappedRunways.Count && !target.Contains(crossGroup))
                    {
                        target.Add(crossGroup);
                        _scratchGroupQueue.Enqueue(crossGroup);
                    }
                }
            }
        }

        private static void LogRequestClearanceOnce(ushort vehicleID, List<int> groups, string cycleLabel, bool logEnabled)
        {
            if (!logEnabled) return;
            bool isLanding = string.Equals(cycleLabel, "Landing", StringComparison.OrdinalIgnoreCase);
            int actCode = isLanding ? ActRequestLandingClearance : ActRequestTakeoffClearance;
            LogOncePerCycle(vehicleID, actCode, false, true,
                string.Format("Aircraft #{0} Requesting {1} clearance for runways {2}",
                    vehicleID, cycleLabel, FormatRunwayGroupList(groups)));
        }

        private static void LogClearanceReceivedOnce(ushort vehicleID, List<int> groups, bool logEnabled)
        {
            if (!logEnabled) return;
            LogOncePerCycle(vehicleID, ActClearanceReceived, false, true,
                string.Format("Aircraft #{0} Clearance received for {1}",
                    vehicleID, FormatRunwayGroupList(groups)));
        }

        private static void LogClearanceDeniedOnce(ushort vehicleID, string operationLabel, List<int> groups,
            string reason, bool startingGoAround, bool logEnabled)
        {
            if (!logEnabled) return;

            string primaryOnly = (groups != null && groups.Count > 0 && groups[0] >= 0)
                ? string.Format("Runway #{0}", groups[0] + 1)
                : "Runway #?";

            string msg = startingGoAround
                ? string.Format("Aircraft #{0} {1} clearance denied for {2} (reason: {3}), starting go around",
                    vehicleID, operationLabel, primaryOnly, reason)
                : string.Format("Aircraft #{0} {1} clearance denied for {2} (reason: {3})",
                    vehicleID, operationLabel, FormatRunwayGroupList(groups), reason);

            LogOncePerCycle(vehicleID, ActClearanceDenied, false, true, msg);
        }

        private static void LogRunwayOrCrossingActionOnce(ushort vehicleID, int runwayGroup, bool isCrossingOnly, bool isTakingOff, bool logEnabled)
        {
            if (!logEnabled || isCrossingOnly) return;
            string rLabel = runwayGroup >= 0 ? string.Format("runway #{0}", runwayGroup + 1) : "runway";
            LogOncePerCycle(vehicleID, ActRunwayAction, false, true,
                string.Format("Aircraft #{0} {1} {2}",
                    vehicleID, isTakingOff ? "Taking off on" : "Landing on", rLabel));
        }

        private static void LogWheelsUpOnce(ushort vehicleID, bool logEnabled)
        {
            if (!logEnabled) return;
            LogOncePerCycle(vehicleID, ActWheelsUp, false, true,
                string.Format("Aircraft #{0} Rotating, positive rate of climb.", vehicleID));
        }

        private static void LogReservationMadeOnce(ushort vehicleID, List<int> groups, string purposeLabel, bool logEnabled)
        {
            if (!logEnabled || groups == null || groups.Count == 0) return;
            LogOncePerCycle(vehicleID, ActReservationMade, false, true,
                string.Format("Aircraft #{0} Reserving {1} for {2}",
                    vehicleID, FormatRunwayGroupList(groups), purposeLabel));
        }

        private static void LogLandingExitOnce(ushort vehicleID, int exitGroup, bool logEnabled)
        {
            if (!logEnabled || exitGroup < 0) return;
            LogOncePerCycle(vehicleID, ActLandingExit, false, true,
                string.Format("Aircraft #{0} Landed exiting runway #{1}",
                    vehicleID, exitGroup + 1));
        }

        private static bool EnsureRunwayGroupReserved(ushort vehicleID, int primaryGroup, string purposeLabel, Vector3 livePos, bool logEnabled)
        {
            if (primaryGroup < 0 || primaryGroup >= HoldShortManager.MappedRunways.Count) return false;
            if (_goingAroundPlanes.ContainsKey(vehicleID)) return false;

            List<int> newlyAcquired = null;

            lock (_reservationLock)
            {
                if (HasReleasedInCurrentCycleLocked(vehicleID) || _departedTakeoffVehicles.Contains(vehicleID))
                {
                    return false;
                }

                int seq = GetCycleSeq(vehicleID);
                if (seq == 0) seq = BumpCycleSeq(vehicleID);
                EnsureEpisode(vehicleID);

                PopulateRunwayAndCrossingGroups(primaryGroup, _scratchGroups);
                if (_scratchGroups.Count == 0) return false;

                if (!_vehicleReservedGroups.TryGetValue(vehicleID, out List<int> ownedList))
                {
                    ownedList = new List<int>(_scratchGroups.Count);
                    _vehicleReservedGroups[vehicleID] = ownedList;
                }

                for (int i = 0; i < _scratchGroups.Count; i++)
                {
                    int grp = _scratchGroups[i];
                    bool newlyClaimed = !_reservedRunways.TryGetValue(grp, out ushort holder) || holder == 0;
                    if (newlyClaimed || holder == vehicleID)
                    {
                        _reservedRunways[grp] = vehicleID;
                        if (!ownedList.Contains(grp))
                        {
                            ownedList.Add(grp);
                        }
                        if (newlyClaimed)
                        {
                            if (newlyAcquired == null) newlyAcquired = new List<int>();
                            newlyAcquired.Add(grp);
                        }
                    }
                }

                if (ownedList.Count > 0)
                {
                    _reservedCycleSeq[vehicleID] = seq;
                    _releasedCycleSeq.Remove(vehicleID);
                    if (!_reservationClaimTime.ContainsKey(vehicleID))
                    {
                        _reservationClaimTime[vehicleID] = Time.realtimeSinceStartup;
                    }
                }
            }

            if (newlyAcquired != null && newlyAcquired.Count > 0)
            {
                LogReservationMadeOnce(vehicleID, newlyAcquired, purposeLabel, logEnabled);
            }

            return newlyAcquired != null;
        }

        private static void ReleaseRunwayLockForVehicle(ushort vehicleID, string releaseReason, bool logRelease,
            bool isTakeoffWheelsUp, bool markCycleCompleted, bool logEnabled)
        {
            ReleaseUnprotectedPrimaryCrossingReservation(vehicleID, logEnabled);
            List<int> releasedGroupsCopy = null;
            bool shouldLogRelease = false;
            string reasonLabel = string.IsNullOrEmpty(releaseReason) ? "other reason" : releaseReason;
            lock (_reservationLock)
            {
                int cycleSeq = GetCycleSeq(vehicleID);
                EnsureEpisode(vehicleID);
                if (markCycleCompleted && isTakeoffWheelsUp)
                {
                    _departedTakeoffVehicles.Add(vehicleID);
                }

                _intersectionProgress.Remove(vehicleID);

                if (HasReleasedInCurrentCycleLocked(vehicleID))
                {
                    _activelyTakingOff.Remove(vehicleID);
                    _vehicleReservedGroups.Remove(vehicleID);
                    return;
                }

                bool hasActiveReservation =
                    HasReservedInCurrentCycleLocked(vehicleID) ||
                    (_vehicleReservedGroups.TryGetValue(vehicleID, out List<int> existingList) && existingList.Count > 0);

                if (!hasActiveReservation)
                {
                    for (int g = 0; g < HoldShortManager.MappedRunways.Count; g++)
                    {
                        if (_reservedRunways.TryGetValue(g, out ushort hId) && hId == vehicleID)
                        {
                            hasActiveReservation = true;
                            break;
                        }
                    }
                }

                int primaryFallback = _takeoffRunwayGroup.TryGetValue(vehicleID, out int tg)
                    ? tg
                    : (_landingReservedRunway.TryGetValue(vehicleID, out int lr)
                        ? lr
                        : (_aircraftPrimaryRunway.TryGetValue(vehicleID, out int pr) ? pr : -1));

                _activelyTakingOff.Remove(vehicleID);
                _takeoffRunwayGroup.Remove(vehicleID);
                _landingReservedRunway.Remove(vehicleID);
                _reservationClaimTime.Remove(vehicleID);

                _scratchReleased.Clear();
                if (_vehicleReservedGroups.TryGetValue(vehicleID, out List<int> trackedGroups))
                {
                    for (int i = 0; i < trackedGroups.Count; i++)
                    {
                        int g = trackedGroups[i];
                        if (_reservedRunways.TryGetValue(g, out ushort holderID) && holderID == vehicleID)
                            _reservedRunways.Remove(g);
                        if (g >= 0 && !_scratchReleased.Contains(g))
                            _scratchReleased.Add(g);
                    }
                    _vehicleReservedGroups.Remove(vehicleID);
                }

                for (int g = 0; g < HoldShortManager.MappedRunways.Count; g++)
                {
                    if (_reservedRunways.TryGetValue(g, out ushort holderID) && holderID == vehicleID)
                    {
                        _reservedRunways.Remove(g);
                        if (!_scratchReleased.Contains(g)) _scratchReleased.Add(g);
                    }
                }

                if (!hasActiveReservation && _scratchReleased.Count == 0)
                {
                    return;
                }

                if (_scratchReleased.Count == 0 && primaryFallback >= 0)
                {
                    PopulateRunwayAndCrossingGroups(primaryFallback, _scratchReleased);
                }

                if (cycleSeq > 0)
                {
                    _releasedCycleSeq[vehicleID] = cycleSeq;
                }
                if (logRelease && logEnabled)
                {
                    releasedGroupsCopy = new List<int>(_scratchReleased);
                    shouldLogRelease = true;
                }
            }

            if (shouldLogRelease)
            {
                string runwaysLabel = releasedGroupsCopy != null && releasedGroupsCopy.Count > 0
                    ? FormatRunwayGroupList(releasedGroupsCopy)
                    : "Runway #?";
                LogOncePerCycle(vehicleID, ActReservationReleased, false, true,
                    string.Format("Aircraft #{0} Released reservations on {1} (reason: {2})",
                        vehicleID, runwaysLabel, reasonLabel));
            }
        }

        private static void ScrubAircraftFromMod(ushort vehicleID, bool aircraftRemoved = false)
        {
            ReleaseCrossingReservationForVehicle(vehicleID, "aircraft scrubbed", false);

            lock (_reservationLock)
            {
                _activelyTakingOff.Remove(vehicleID);
                _takeoffRunwayGroup.Remove(vehicleID);
                _landingReservedRunway.Remove(vehicleID);
                _reservationClaimTime.Remove(vehicleID);
                _intersectionProgress.Remove(vehicleID);
                _goAroundCount.Remove(vehicleID);

                if (_vehicleReservedGroups.TryGetValue(vehicleID, out List<int> trackedGroups))
                {
                    for (int i = 0; i < trackedGroups.Count; i++)
                    {
                        int g = trackedGroups[i];
                        if (_reservedRunways.TryGetValue(g, out ushort holderID) && holderID == vehicleID)
                            _reservedRunways.Remove(g);
                    }
                    _vehicleReservedGroups.Remove(vehicleID);
                }

                for (int g = 0; g < HoldShortManager.MappedRunways.Count; g++)
                {
                    if (_reservedRunways.TryGetValue(g, out ushort holderID) && holderID == vehicleID)
                        _reservedRunways.Remove(g);
                }

                _aircraftCycle.Remove(vehicleID);
                _aircraftEpisodeSeq.Remove(vehicleID);
                _aircraftCycleSeq.Remove(vehicleID);
                _aircraftPrimaryRunway.Remove(vehicleID);
                _reservedCycleSeq.Remove(vehicleID);
                _releasedCycleSeq.Remove(vehicleID);
                _pendingTakeoffRunwayGroup.Remove(vehicleID);
                _crossingHoldFromMarker.Remove(vehicleID);
                _crossingHoldFromPrimaryRunway.Remove(vehicleID);
            }

            _landedStationarySince.Remove(vehicleID);
            ResetVehicleEpisodeLogState(vehicleID);
            if (aircraftRemoved)
            {
                ResetVehicleFlightActionLogState(vehicleID);
                lock (_detectedAircraftLogLock)
                {
                    _detectedAircraftLogged.Remove(vehicleID);
                    _vanillaActionLogged.RemoveWhere(key => (ushort)(key >> 48) == vehicleID);
                    _cycleActionLogged.RemoveWhere(key => (ushort)(key >> 48) == vehicleID);
                }
            }
            ClearVehicleHoldTimer(vehicleID);
            _holdAnchors.Remove(vehicleID);
            _holdStopDirections.Remove(vehicleID);
            _holdHeadings.Remove(vehicleID);
            _holdBrakePositions.Remove(vehicleID);
            _holdBrakeSpeeds.Remove(vehicleID);
            _holdBrakeStartPositions.Remove(vehicleID);
            _holdBrakeInitialSpeeds.Remove(vehicleID);
            _holdBrakeElapsed.Remove(vehicleID);
            _markerEpisodes.Remove(vehicleID);
            _holdingAtMarker.Remove(vehicleID);
            _waitingVehicles.Remove(vehicleID);
            _committedRollingVehicles.Remove(vehicleID);
            _landingVehicles.Remove(vehicleID);
            _rolloutOrExitVehicles.Remove(vehicleID);
            _holdingForTakeoff.Remove(vehicleID);
            _departedTakeoffVehicles.Remove(vehicleID);
            _goingAroundPlanes.Remove(vehicleID);
            RefreshActiveHoldFlag();
        }

        private static void AuditReservationsAndStaleTakeoffs(float nowRealtime, bool logEnabled)
        {
            HoldShortManager.VehicleSnapshot[] snaps = HoldShortManager.VehicleSnapshots;
            _scratchHoldersToClear.Clear();
            _scratchOrphanGroups.Clear();

            lock (_reservationLock)
            {
                _scratchOrphanGroups.Clear();
                foreach (KeyValuePair<int, ushort> kvp in _crossingHoldOwners)
                {
                    ushort ownerId = kvp.Value;
                    if (!IsCrossingOwnerValidLocked(ownerId))
                    {
                        _scratchOrphanGroups.Add(kvp.Key);
                    }
                }
                for (int i = 0; i < _scratchOrphanGroups.Count; i++)
                {
                    int g = _scratchOrphanGroups[i];
                    if (_crossingHoldOwners.TryGetValue(g, out ushort oldOwner))
                    {
                        _crossingHoldRunwayByOwner.Remove(oldOwner);
                        _crossingHoldFromMarker.Remove(oldOwner);
                        _crossingHoldFromPrimaryRunway.Remove(oldOwner);
                    }
                    _crossingHoldOwners.Remove(g);
                }

                _scratchOrphanGroups.Clear();
                foreach (KeyValuePair<int, ushort> kvp in _reservedRunways)
                {
                    int grp = kvp.Key;
                    ushort holderID = kvp.Value;
                    if (holderID == 0 || holderID >= snaps.Length)
                    {
                        _scratchOrphanGroups.Add(grp);
                        continue;
                    }

                    HoldShortManager.VehicleSnapshot snap = snaps[holderID];
                    if (!snap.IsCreatedValid || _goingAroundPlanes.ContainsKey(holderID) || HasReleasedInCurrentCycleLocked(holderID))
                    {
                        _scratchHoldersToClear.Add(holderID);
                        continue;
                    }

                    if (_activelyTakingOff.Contains(holderID) &&
                        !_departedTakeoffVehicles.Contains(holderID) &&
                        !snap.IsTakingOff &&
                        snap.SpeedSqr < 0.04f &&
                        _reservationClaimTime.TryGetValue(holderID, out float takeoffClaimTime) &&
                        (nowRealtime - takeoffClaimTime) > MaxTakeoffReservationHoldSeconds)
                    {
                        _scratchHoldersToClear.Add(holderID);
                    }
                }

                for (int i = 0; i < _scratchOrphanGroups.Count; i++)
                    _reservedRunways.Remove(_scratchOrphanGroups[i]);
            }

            foreach (ushort staleId in _scratchHoldersToClear)
            {
                if (staleId == 0 || staleId >= snaps.Length) continue;
                bool isVanilla = snaps[staleId].OriginKind == AircraftOriginKind.Vanilla;
                int epSeq = EnsureEpisode(staleId);
                string message = string.Format("Aircraft #{0} Audit failsafe scrubbing stuck aircraft and handing control back to game", staleId);
                if (isVanilla)
                {
                    LogVanillaActionOnce(staleId, ActAuditRelease, logEnabled, message);
                }
                else
                {
                    LogOncePerEpisode(staleId, epSeq, ActAuditRelease, false, logEnabled, message);
                }
                ScrubAircraftFromMod(staleId);
            }
        }

        // ==========================================
        // SIMPLE, ZERO-JERK STOP & MOTIONLESS HOLD
        // ==========================================
        private static void WriteStoppedFrameState(
            ref Vehicle vehicleData, ref Vehicle.Frame frameData,
            Vector3 stopPos, Quaternion stopRot)
        {
            frameData.m_position = stopPos;
            frameData.m_rotation = stopRot;
            frameData.m_velocity = Vector3.zero;
            frameData.m_angleVelocity = 0f;

            vehicleData.m_frame0.m_position = stopPos;
            vehicleData.m_frame1.m_position = stopPos;
            vehicleData.m_frame0.m_rotation = stopRot;
            vehicleData.m_frame1.m_rotation = stopRot;
            vehicleData.m_frame0.m_velocity = Vector3.zero;
            vehicleData.m_frame1.m_velocity = Vector3.zero;
            vehicleData.m_frame0.m_angleVelocity = 0f;
            vehicleData.m_frame1.m_angleVelocity = 0f;
        }

        private static void HoldAircraftInPlace(
            ushort vehicleID, ref Vehicle vehicleData, ref Vehicle.Frame frameData,
            Vector3 currentPos, float nowRealtime)
        {
            // An established anchor remains authoritative until an explicit release removes it.
            if (_holdAnchors.TryGetValue(vehicleID, out Vector3 anchorPos))
            {
                Quaternion anchorRot = _holdHeadings.TryGetValue(vehicleID, out Quaternion savedRot)
                    ? savedRot
                    : frameData.m_rotation;
                _waitingVehicles.Add(vehicleID);
                _hasAnyActiveHolds = true;
                _holdHeadings[vehicleID] = anchorRot;
                WriteStoppedFrameState(ref vehicleData, ref frameData, anchorPos, anchorRot);
                return;
            }

            if (_committedRollingVehicles.Contains(vehicleID) ||
                _activelyTakingOff.Contains(vehicleID) ||
                _landingVehicles.Contains(vehicleID) ||
                _rolloutOrExitVehicles.Contains(vehicleID))
            {
                HandBackToGameAI(vehicleID);
                return;
            }

            _waitingVehicles.Add(vehicleID);
            _hasAnyActiveHolds = true;

            Quaternion stopHeading = _holdHeadings.TryGetValue(vehicleID, out Quaternion savedHeading)
                ? savedHeading
                : frameData.m_rotation;
            _holdHeadings[vehicleID] = stopHeading;

            Vector3 horizontalVelocity = new Vector3(frameData.m_velocity.x, 0f, frameData.m_velocity.z);
            if (!_holdBrakeInitialSpeeds.TryGetValue(vehicleID, out float initialSpeed))
            {
                initialSpeed = horizontalVelocity.magnitude;
                if (initialSpeed <= StopAnchorSpeedThreshold)
                {
                    _holdAnchors[vehicleID] = currentPos;
                    _holdStopDirections[vehicleID] = Vector3.zero;
                    StampVehicleHoldStart(vehicleID, nowRealtime);
                    WriteStoppedFrameState(ref vehicleData, ref frameData, currentPos, stopHeading);
                    return;
                }

                _holdBrakeStartPositions[vehicleID] = currentPos;
                _holdBrakeInitialSpeeds[vehicleID] = initialSpeed;
                _holdBrakeElapsed[vehicleID] = 0f;

                Vector3 brakeDirection = horizontalVelocity / initialSpeed;
                _holdStopDirections[vehicleID] = brakeDirection;
            }

            float dt = Time.fixedDeltaTime > 0.0001f ? Mathf.Min(Time.fixedDeltaTime, 0.05f) : 0.02f;
            float elapsed = _holdBrakeElapsed.TryGetValue(vehicleID, out float priorElapsed)
                ? priorElapsed + dt
                : dt;
            float decel = Mathf.Max(0.01f, SmoothDecelBase + initialSpeed * SmoothDecelLinear);
            float stopTime = initialSpeed / decel;
            float trajectoryTime = Mathf.Min(elapsed, stopTime);
            float distance = initialSpeed * trajectoryTime - 0.5f * decel * trajectoryTime * trajectoryTime;
            float stopDistance = 0.5f * initialSpeed * stopTime;
            distance = Mathf.Clamp(distance, 0f, stopDistance);

            Vector3 brakeStart = _holdBrakeStartPositions[vehicleID];
            Vector3 brakeDir = _holdStopDirections[vehicleID];
            Vector3 trajectoryPosition = brakeStart + brakeDir * distance;
            _holdBrakeElapsed[vehicleID] = elapsed;
            _holdBrakePositions[vehicleID] = trajectoryPosition;

            if (elapsed >= stopTime)
            {
                _holdAnchors[vehicleID] = trajectoryPosition;
                _holdBrakePositions.Remove(vehicleID);
                _holdBrakeSpeeds.Remove(vehicleID);
                _holdBrakeStartPositions.Remove(vehicleID);
                _holdBrakeInitialSpeeds.Remove(vehicleID);
                _holdBrakeElapsed.Remove(vehicleID);
                StampVehicleHoldStart(vehicleID, nowRealtime);
                WriteStoppedFrameState(ref vehicleData, ref frameData, trajectoryPosition, stopHeading);
                return;
            }

            _holdBrakeSpeeds[vehicleID] = Mathf.Max(0f, initialSpeed - decel * trajectoryTime);
            frameData.m_position = trajectoryPosition;
            frameData.m_rotation = stopHeading;
            frameData.m_velocity = Vector3.zero;
            frameData.m_angleVelocity = 0f;

            vehicleData.m_frame0.m_position = trajectoryPosition;
            vehicleData.m_frame1.m_position = trajectoryPosition;
            vehicleData.m_frame0.m_rotation = stopHeading;
            vehicleData.m_frame1.m_rotation = stopHeading;
            vehicleData.m_frame0.m_velocity = Vector3.zero;
            vehicleData.m_frame1.m_velocity = Vector3.zero;
            vehicleData.m_frame0.m_angleVelocity = 0f;
            vehicleData.m_frame1.m_angleVelocity = 0f;
        }

        private static void HandBackToGameAI(ushort vehicleID)
        {
            _holdAnchors.Remove(vehicleID);
            _holdStopDirections.Remove(vehicleID);
            _holdHeadings.Remove(vehicleID);
            _holdBrakePositions.Remove(vehicleID);
            _holdBrakeSpeeds.Remove(vehicleID);
            _holdBrakeStartPositions.Remove(vehicleID);
            _holdBrakeInitialSpeeds.Remove(vehicleID);
            _holdBrakeElapsed.Remove(vehicleID);
            _holdingAtMarker.Remove(vehicleID);
            _waitingVehicles.Remove(vehicleID);
            if (!_holdingForTakeoff.Contains(vehicleID))
            {
                ClearVehicleHoldTimer(vehicleID);
            }
            RefreshActiveHoldFlag();
        }

        private static void ReleaseTakeoffHold(ushort vehicleID)
        {
            _holdAnchors.Remove(vehicleID);
            _holdStopDirections.Remove(vehicleID);
            _holdHeadings.Remove(vehicleID);
            _holdBrakePositions.Remove(vehicleID);
            _holdBrakeSpeeds.Remove(vehicleID);
            _holdBrakeStartPositions.Remove(vehicleID);
            _holdBrakeInitialSpeeds.Remove(vehicleID);
            _holdBrakeElapsed.Remove(vehicleID);
            _waitingVehicles.Remove(vehicleID);
            _holdingForTakeoff.Remove(vehicleID);
            if (!_holdingAtMarker.Contains(vehicleID))
            {
                ClearVehicleHoldTimer(vehicleID);
            }
            RefreshActiveHoldFlag();
        }

        private static void CommitToRolling(ushort vehicleID, bool isLandingRun, int primaryRunwayGroup, Vector3 livePos, bool logEnabled)
        {
            ReleaseTakeoffHold(vehicleID);
            HandBackToGameAI(vehicleID);
            ClearVehicleHoldTimer(vehicleID);
            _markerEpisodes.Remove(vehicleID);
            bool newlyCommittedToRolling = _committedRollingVehicles.Add(vehicleID);

            if (isLandingRun)
            {
                _landingVehicles.Add(vehicleID);
                _rolloutOrExitVehicles.Add(vehicleID);
            }
            else
            {
                _landingVehicles.Remove(vehicleID);
                _rolloutOrExitVehicles.Remove(vehicleID);
            }

            if (primaryRunwayGroup >= 0)
            {
                if (HoldShortConfig.Instance.EnableRunwayReservations)
                {
                    EnsureRunwayGroupReserved(vehicleID, primaryRunwayGroup, isLandingRun ? "landing" : "takeoff", livePos, logEnabled);
                }
                if (HoldShortConfig.Instance.EnableTaxiwayCrossingHold && HoldShortManager.RunwayHasProtectedMarkers(primaryRunwayGroup))
                {
                    TryClaimOrHoldCrossingReservation(vehicleID, primaryRunwayGroup, false, logEnabled, out _);
                }
            }

            RefreshActiveHoldFlag();
            if (newlyCommittedToRolling)
            {
                LogRunwayOrCrossingActionOnce(vehicleID, primaryRunwayGroup, false, !isLandingRun, logEnabled);
            }
        }

        private static int FindRunwayGroupForPosition(Vector3 pos, float maxDistanceXZ)
        {
            int bestGroup = -1;
            float bestDistSqr = maxDistanceXZ * maxDistanceXZ;
            for (int g = 0; g < HoldShortManager.MappedRunways.Count; g++)
            {
                List<ushort> group = HoldShortManager.MappedRunways[g].SegmentIDs;
                for (int i = 0; i < group.Count; i++)
                {
                    HoldShortManager.GetSegmentPoints(group[i], out Vector3 start, out Vector3 end);
                    float d = HoldShortManager.DistanceToSegmentXZ(pos, start, end);
                    float dSqr = d * d;
                    if (dSqr <= bestDistSqr)
                    {
                        bestDistSqr = dSqr;
                        bestGroup = g;
                    }
                }
            }
            return bestGroup;
        }

        private static int FindTakeoffRunwayGroup(Vector3 livePos, int mappedEntryGroup, int runwayGroupOnPos,
            bool hasLandingFlag, bool isExitingAfterLanding)
        {
            if (isExitingAfterLanding || hasLandingFlag) return -1;
            if (mappedEntryGroup >= 0) return mappedEntryGroup;
            if (runwayGroupOnPos >= 0) return runwayGroupOnPos;

            float px = livePos.x, pz = livePos.z;
            for (int g = 0; g < HoldShortManager.MappedRunways.Count; g++)
            {
                RunwayGroupInfo r = HoldShortManager.MappedRunways[g];
                if (r.EntryNodeID != 0)
                {
                    float dx = px - r.EntryNodePos.x;
                    float dz = pz - r.EntryNodePos.z;
                    if (dx * dx + dz * dz <= 48f * 48f)
                    {
                        return g;
                    }
                }
            }

            return -1;
        }

        private static bool EvaluateRunwayAvailabilityLocked(ushort vehicleID, List<int> groups, bool logEnabled,
            out string denyReason)
        {
            denyReason = null;

            if (groups == null || groups.Count == 0)
            {
                if (logEnabled) denyReason = "no mapped runway group";
                return false;
            }

            HoldShortManager.VehicleSnapshot[] snaps = HoldShortManager.VehicleSnapshots;

            for (int i = 0; i < groups.Count; i++)
            {
                int grp = groups[i];
                if (_reservedRunways.TryGetValue(grp, out ushort holderID) && holderID != 0 && holderID != vehicleID)
                {
                    if (HasReleasedInCurrentCycleLocked(holderID))
                    {
                        _reservedRunways.Remove(grp);
                        continue;
                    }
                    if (holderID >= snaps.Length || !snaps[holderID].IsCreatedValid)
                    {
                        _reservedRunways.Remove(grp);
                    }
                    else
                    {
                        if (logEnabled)
                        {
                            string holderOperation = GetReservationOperationLabelLocked(holderID);
                            denyReason = string.Format("{0} reserved by {1} Aircraft #{2}.",
                                FormatRunwayGroupList(groups), holderOperation, holderID);
                        }
                        return false;
                    }
                }
            }

            _scratchGroupLookup.Clear();
            for (int i = 0; i < groups.Count; i++) _scratchGroupLookup.Add(groups[i]);

            foreach (KeyValuePair<ushort, List<int>> kvp in _vehicleReservedGroups)
            {
                ushort otherID = kvp.Key;
                if (otherID == 0 || otherID == vehicleID) continue;
                if (!OwnsActiveCycleReservationLocked(otherID)) continue;
                if (otherID < snaps.Length && !snaps[otherID].IsCreatedValid) continue;

                List<int> otherGroups = kvp.Value;
                if (otherGroups == null) continue;
                for (int j = 0; j < otherGroups.Count; j++)
                {
                    int lockedGrp = otherGroups[j];
                    if (_scratchGroupLookup.Contains(lockedGrp))
                    {
                        if (logEnabled)
                        {
                            string holderOperation = GetReservationOperationLabelLocked(otherID);
                            denyReason = string.Format("{0} reserved by {1} Aircraft #{2}.",
                                FormatRunwayGroupList(groups), holderOperation, otherID);
                        }
                        return false;
                    }
                }
            }

            return true;
        }

        private static string GetReservationOperationLabelLocked(ushort vehicleID)
        {
            if (_activelyTakingOff.Contains(vehicleID) || _takeoffRunwayGroup.ContainsKey(vehicleID))
                return "TakeOff";
            if (_landingVehicles.Contains(vehicleID) || _rolloutOrExitVehicles.Contains(vehicleID) ||
                _landingReservedRunway.ContainsKey(vehicleID))
                return "Landing";

            HoldShortManager.VehicleSnapshot[] snapshots = HoldShortManager.VehicleSnapshots;
            if (vehicleID < snapshots.Length && snapshots[vehicleID].IsLanding)
                return "Landing";
            return "TakeOff";
        }

        private static string GetCrossingConflictActionLocked(ushort vehicleID)
        {
            if (_crossingHoldFromMarker.Contains(vehicleID)) return "crossing";
            return string.Equals(GetReservationOperationLabelLocked(vehicleID), "Landing", StringComparison.OrdinalIgnoreCase)
                ? "landing"
                : "taking off";
        }

        private static bool TryReserveRunwayForTakeoff(ushort vehicleID, int runwayGroup, Vector3 livePos, bool logEnabled,
            out string denyReason)
        {
            denyReason = null;

            if (_rolloutOrExitVehicles.Contains(vehicleID) || _landingVehicles.Contains(vehicleID))
            {
                denyReason = "aircraft is in landing rollout/exit";
                return false;
            }
            if (_goingAroundPlanes.ContainsKey(vehicleID)) { denyReason = "aircraft is executing a go-around"; return false; }
            if (runwayGroup < 0) { denyReason = "no valid takeoff runway group"; return false; }

            List<int> reservedToLog = null;

            lock (_reservationLock)
            {
                int seq = GetCycleSeq(vehicleID);
                if (HasReservedInCurrentCycleLocked(vehicleID) || HasReleasedInCurrentCycleLocked(vehicleID) || _departedTakeoffVehicles.Contains(vehicleID))
                {
                    denyReason = "takeoff reservation already used in this cycle";
                    return false;
                }

                PopulateRunwayAndCrossingGroups(runwayGroup, _scratchGroups);
                if (_scratchGroups.Count == 0) { denyReason = "no mapped runway group"; return false; }

                LogRequestClearanceOnce(vehicleID, _scratchGroups, "Take off", logEnabled);

                if (!EvaluateRunwayAvailabilityLocked(vehicleID, _scratchGroups, logEnabled, out denyReason))
                {
                    return false;
                }

                List<int> reservedList = new List<int>(_scratchGroups);
                List<int> newlyReservedGroups = null;
                for (int i = 0; i < reservedList.Count; i++)
                {
                    int group = reservedList[i];
                    if (!_reservedRunways.TryGetValue(group, out ushort holder) || holder != vehicleID)
                    {
                        if (newlyReservedGroups == null) newlyReservedGroups = new List<int>();
                        newlyReservedGroups.Add(group);
                    }
                }

                _reservedCycleSeq[vehicleID] = seq;
                _departedTakeoffVehicles.Remove(vehicleID);
                _activelyTakingOff.Add(vehicleID);
                _takeoffRunwayGroup[vehicleID] = runwayGroup;
                if (newlyReservedGroups != null && newlyReservedGroups.Count > 0)
                {
                    _reservationClaimTime[vehicleID] = Time.realtimeSinceStartup;
                }
                InitializeIntersectionTracking(vehicleID, runwayGroup);

                _vehicleReservedGroups[vehicleID] = reservedList;
                for (int i = 0; i < reservedList.Count; i++)
                    _reservedRunways[reservedList[i]] = vehicleID;

                reservedToLog = newlyReservedGroups;
            }

            if (HoldShortConfig.Instance.EnableTaxiwayCrossingHold &&
                HoldShortManager.RunwayHasProtectedMarkers(runwayGroup))
            {
                if (!TryClaimOrHoldCrossingReservation(vehicleID, runwayGroup, false, logEnabled, out ushort crossingOwnerID))
                {
                    RollbackUncommittedTakeoffReservation(vehicleID);
                    denyReason = crossingOwnerID > 0
                        ? string.Format("crossing runway protected by conflicting {0} Aircraft #{1}",
                            GetCrossingConflictActionLocked(crossingOwnerID), crossingOwnerID)
                        : "crossing runway protected by another reservation";
                    return false;
                }
            }

            if (reservedToLog != null && reservedToLog.Count > 0)
            {
                LogClearanceReceivedOnce(vehicleID, reservedToLog, logEnabled);
                LogReservationMadeOnce(vehicleID, reservedToLog, "takeoff", logEnabled);
            }
            return true;
        }

        private static void RollbackUncommittedTakeoffReservation(ushort vehicleID)
        {
            lock (_reservationLock)
            {
                if (_vehicleReservedGroups.TryGetValue(vehicleID, out List<int> groups))
                {
                    for (int i = 0; i < groups.Count; i++)
                    {
                        int group = groups[i];
                        if (_reservedRunways.TryGetValue(group, out ushort holderID) && holderID == vehicleID)
                        {
                            _reservedRunways.Remove(group);
                        }
                    }
                    _vehicleReservedGroups.Remove(vehicleID);
                }

                _activelyTakingOff.Remove(vehicleID);
                _reservationClaimTime.Remove(vehicleID);
                _reservedCycleSeq.Remove(vehicleID);
                _intersectionProgress.Remove(vehicleID);
            }
        }

        private static void RollbackUncommittedLandingReservation(ushort vehicleID)
        {
            lock (_reservationLock)
            {
                if (_vehicleReservedGroups.TryGetValue(vehicleID, out List<int> groups))
                {
                    for (int i = 0; i < groups.Count; i++)
                    {
                        int group = groups[i];
                        if (_reservedRunways.TryGetValue(group, out ushort holderID) && holderID == vehicleID)
                        {
                            _reservedRunways.Remove(group);
                        }
                    }
                    _vehicleReservedGroups.Remove(vehicleID);
                }

                _landingReservedRunway.Remove(vehicleID);
                _reservationClaimTime.Remove(vehicleID);
                _reservedCycleSeq.Remove(vehicleID);
                _intersectionProgress.Remove(vehicleID);
            }
        }

        private static bool TryReserveRunwayForLanding(ushort vehicleID, int runwayGroup, Vector3 livePos, bool logEnabled,
            out string denyReason)
        {
            denyReason = null;

            if (_goingAroundPlanes.ContainsKey(vehicleID)) { denyReason = "aircraft is already in a go-around"; return false; }
            if (runwayGroup < 0) { denyReason = "no valid landing runway group"; return false; }

            List<int> reservedToLog = null;

            lock (_reservationLock)
            {
                int seq = GetCycleSeq(vehicleID);
                if (HasReservedInCurrentCycleLocked(vehicleID) || HasReleasedInCurrentCycleLocked(vehicleID))
                {
                    denyReason = "landing reservation already used in this cycle";
                    return false;
                }

                PopulateRunwayAndCrossingGroups(runwayGroup, _scratchGroups);
                if (_scratchGroups.Count == 0) { denyReason = "no mapped runway group"; return false; }

                LogRequestClearanceOnce(vehicleID, _scratchGroups, "Landing", logEnabled);

                if (!EvaluateRunwayAvailabilityLocked(vehicleID, _scratchGroups, logEnabled, out denyReason))
                {
                    return false;
                }

                List<int> reservedList = new List<int>(_scratchGroups);
                List<int> newlyReservedGroups = null;
                for (int i = 0; i < reservedList.Count; i++)
                {
                    int group = reservedList[i];
                    if (!_reservedRunways.TryGetValue(group, out ushort holder) || holder != vehicleID)
                    {
                        if (newlyReservedGroups == null) newlyReservedGroups = new List<int>();
                        newlyReservedGroups.Add(group);
                    }
                }

                _reservedCycleSeq[vehicleID] = seq;
                _landingReservedRunway[vehicleID] = runwayGroup;
                _rolloutOrExitVehicles.Add(vehicleID);
                if (newlyReservedGroups != null && newlyReservedGroups.Count > 0)
                {
                    _reservationClaimTime[vehicleID] = Time.realtimeSinceStartup;
                }
                InitializeIntersectionTracking(vehicleID, runwayGroup);

                _vehicleReservedGroups[vehicleID] = reservedList;
                for (int i = 0; i < reservedList.Count; i++)
                    _reservedRunways[reservedList[i]] = vehicleID;

                reservedToLog = newlyReservedGroups;
            }

            if (HoldShortConfig.Instance.EnableTaxiwayCrossingHold &&
                HoldShortManager.RunwayHasProtectedMarkers(runwayGroup))
            {
                if (!TryClaimOrHoldCrossingReservation(vehicleID, runwayGroup, false, logEnabled, out ushort crossingOwnerID))
                {
                    RollbackUncommittedLandingReservation(vehicleID);
                    denyReason = crossingOwnerID > 0
                        ? string.Format("crossing runway protected by conflicting {0} Aircraft #{1}",
                            GetCrossingConflictActionLocked(crossingOwnerID), crossingOwnerID)
                        : "crossing runway protected by another reservation";
                    return false;
                }
            }

            if (reservedToLog != null && reservedToLog.Count > 0)
            {
                LogClearanceReceivedOnce(vehicleID, reservedToLog, logEnabled);
                LogReservationMadeOnce(vehicleID, reservedToLog, "landing", logEnabled);
            }
            return true;
        }

        public static void SimulationStepPostfix(ushort vehicleID, ref Vehicle vehicleData, ref Vehicle.Frame frameData, ushort leaderID, ref Vehicle leaderData, int lodPhysics)
        {
            if (!_hasAnyActiveHolds) return;
            if (!HoldShortConfig.Instance.EnableMod) return;

            try
            {
                if (_goingAroundPlanes.ContainsKey(vehicleID)) return;
                if (_holdAnchors.TryGetValue(vehicleID, out Vector3 anchorPos) && IsInActiveHoldState(vehicleID))
                {
                    Quaternion anchorRot = _holdHeadings.TryGetValue(vehicleID, out Quaternion savedRot)
                        ? savedRot
                        : frameData.m_rotation;
                    _holdHeadings[vehicleID] = anchorRot;
                    WriteStoppedFrameState(ref vehicleData, ref frameData, anchorPos, anchorRot);
                }
            }
            catch (Exception ex)
            {
                if (HoldShortConfig.Instance.EnableDebugLogging)
                {
                    LogWarningOncePerCycle(vehicleID, ActSimulationStepError, false, true,
                        string.Format("Aircraft #{0} Encountered error while enforcing stationary hold: {1}", vehicleID, ex));
                }
            }
        }

        private static float GetRunwayAltitudeY(int runwayGroup, Vector3 fallbackPos)
        {
            if (runwayGroup >= 0 && runwayGroup < HoldShortManager.RunwayAltitudeY.Length)
                return HoldShortManager.RunwayAltitudeY[runwayGroup];
            return fallbackPos.y;
        }

        private static float ResolveVanillaTargetRunwayY(ref Vehicle vehicleData, Vector3 currentPos)
        {
            if (HasNonZeroTargetXYZ(vehicleData.m_targetPos0) && IsWithinPlayableMapBounds(vehicleData.m_targetPos0.x, vehicleData.m_targetPos0.z))
            {
                float ty = vehicleData.m_targetPos0.y;
                if (ty > -50f && ty < 2000f)
                {
                    return ty;
                }
            }
            if (Singleton<TerrainManager>.exists)
            {
                return TerrainManager.instance.SampleRawHeightSmooth(currentPos.x, currentPos.z);
            }
            return currentPos.y - VanillaTriggerAglTarget;
        }

        private static ushort FindConflictingVanillaRunwayAircraft(
            ushort selfID, Vector3 selfPos, Vector2 dirXZ, float detectionRange)
        {
            float perpX = -dirXZ.y;
            float perpZ = dirXZ.x;
            float maxAllowedY = selfPos.y + VanillaSameOrLowerAltitudeMargin;
            HoldShortManager.VehicleSnapshot[] snaps = HoldShortManager.VehicleSnapshots;
            ushort[] activeIDs = HoldShortManager.ActivePlaneIDs;
            int activeCount = Math.Min(HoldShortManager.ActivePlaneCount, activeIDs.Length);
            bool hasTerrain = Singleton<TerrainManager>.exists;
            TerrainManager tm = hasTerrain ? TerrainManager.instance : null;

            for (int i = 0; i < activeCount; i++)
            {
                ushort otherId = activeIDs[i];
                if (otherId == 0 || otherId >= snaps.Length) continue;
                HoldShortManager.VehicleSnapshot other = snaps[otherId];
                if (!other.IsTargetPlane || other.ID == selfID) continue;
                if (_goingAroundPlanes.ContainsKey(other.ID)) continue;
                if (!IsWithinPlayableMapBounds(other.Position.x, other.Position.z)) continue;

                float relX = other.Position.x - selfPos.x;
                float relZ = other.Position.z - selfPos.z;
                float forwardDist = relX * dirXZ.x + relZ * dirXZ.y;
                if (forwardDist <= 0f || forwardDist > detectionRange) continue;

                float lateralDist = Mathf.Abs(relX * perpX + relZ * perpZ);
                if (lateralDist > VanillaCorridorHalfWidth) continue;

                bool sameOrLowerApproach = other.Position.y <= maxAllowedY;
                float terrainYAtOther = hasTerrain
                    ? tm.SampleRawHeightSmooth(other.Position.x, other.Position.z)
                    : (selfPos.y - VanillaTriggerAglTarget);
                bool waitingNearRunwayExit = !other.IsFlying &&
                                            Mathf.Abs(other.Position.y - terrainYAtOther) <= VanillaExitWaitElevationTolerance &&
                                            other.Position.y <= selfPos.y + VanillaExitWaitElevationTolerance;

                if (sameOrLowerApproach || waitingNearRunwayExit)
                {
                    return other.ID;
                }
            }

            return 0;
        }

        // ==========================================
        // 5. TARGET-ONLY GO-AROUND WAYPOINT PLANNER
        // ==========================================
        private static GoAroundState BuildGoAroundWaypoints(
            ushort vehicleID, ref Vehicle vehicleData, ref Vehicle.Frame frameData,
            Vector3 currentPos, int runwayGroup, float runwayAltitudeY, HoldShortConfig cfg,
            bool isVanilla, Vector3? vanillaTargetPoint, int attemptNumber, bool isMaxAttempt)
        {
            Vector2 headingXZ = Vector2.zero;
            bool mappedHeading = false;

            if (runwayGroup >= 0 && runwayGroup < HoldShortManager.MappedRunways.Count)
            {
                RunwayGroupInfo rInfo = HoldShortManager.MappedRunways[runwayGroup];
                if (rInfo.TravelDirXZ.sqrMagnitude > 0.0001f)
                {
                    headingXZ = rInfo.TravelDirXZ.normalized;
                    mappedHeading = true;
                }
            }

            if (headingXZ.sqrMagnitude < 0.0001f)
            {
                Vector3 fwd = frameData.m_rotation * Vector3.forward;
                float fSqr = fwd.x * fwd.x + fwd.z * fwd.z;
                if (fSqr > 0.0001f)
                {
                    float inv = 1f / Mathf.Sqrt(fSqr);
                    headingXZ = new Vector2(fwd.x * inv, fwd.z * inv);
                }
                else
                {
                    float vSqr = frameData.m_velocity.x * frameData.m_velocity.x + frameData.m_velocity.z * frameData.m_velocity.z;
                    if (vSqr > 0.04f)
                    {
                        float inv = 1f / Mathf.Sqrt(vSqr);
                        headingXZ = new Vector2(frameData.m_velocity.x * inv, frameData.m_velocity.z * inv);
                    }
                    else
                    {
                        headingXZ = Vector2.up;
                    }
                }
            }
            headingXZ.Normalize();

            if (mappedHeading)
            {
                Vector3 aircraftForward = frameData.m_rotation * Vector3.forward;
                Vector2 aircraftHeading = new Vector2(aircraftForward.x, aircraftForward.z);
                if (aircraftHeading.sqrMagnitude > 0.0001f)
                {
                    aircraftHeading.Normalize();
                    if (Vector2.Dot(headingXZ, aircraftHeading) < 0f)
                    {
                        headingXZ = -headingXZ;
                    }
                }
            }

            Vector3 origLandingTarget;
            if (vanillaTargetPoint.HasValue && HasNonZeroTargetXYZ(vanillaTargetPoint.Value))
            {
                origLandingTarget = vanillaTargetPoint.Value;
            }
            else if (HasNonZeroTargetXYZ(vehicleData.m_targetPos0))
            {
                origLandingTarget = new Vector3(vehicleData.m_targetPos0.x, vehicleData.m_targetPos0.y, vehicleData.m_targetPos0.z);
            }
            else if (HasNonZeroTargetXYZ(vehicleData.m_targetPos1))
            {
                origLandingTarget = new Vector3(vehicleData.m_targetPos1.x, vehicleData.m_targetPos1.y, vehicleData.m_targetPos1.z);
            }
            else if (runwayGroup >= 0 && runwayGroup < HoldShortManager.MappedRunways.Count)
            {
                RunwayGroupInfo rInfo = HoldShortManager.MappedRunways[runwayGroup];
                origLandingTarget = rInfo.EntryNodeID != 0
                    ? rInfo.EntryNodePos
                    : new Vector3(rInfo.ApproachStartXZ.x, runwayAltitudeY, rInfo.ApproachStartXZ.y);
            }
            else
            {
                origLandingTarget = new Vector3(currentPos.x + headingXZ.x * 1200f, runwayAltitudeY, currentPos.z + headingXZ.y * 1200f);
            }

            float effectiveRunwayY = runwayGroup >= 0
                ? GetRunwayAltitudeY(runwayGroup, origLandingTarget)
                : (origLandingTarget.y > -50f && origLandingTarget.y < 2000f ? origLandingTarget.y : runwayAltitudeY);

            GoAroundPatternType pattern = cfg.GoAroundPattern;
            Vector2 leftVecXZ = new Vector2(-headingXZ.y, headingXZ.x);
            Vector2 sideSignXZ = (pattern == GoAroundPatternType.RightHand) ? -leftVecXZ : leftVecXZ;

            float baseWidth = Mathf.Clamp(cfg.GoAroundPatternWidth, 250f, 750f);
            float baseClimbout = Mathf.Clamp(cfg.GoAroundClimboutDistance, 500f, 1500f);
            float patternWidth = Mathf.Clamp(baseWidth * NextVarianceFactor(), 200f, 900f);
            float climboutDist = baseClimbout;
            float approachDistM = Mathf.Max(MinFinalApproachDistanceMeters,
                (MinFinalApproachDistanceMeters + 100f) * NextVarianceFactor());

            float wp1Y = currentPos.y + climboutDist * ClimbTanPitch;
            Vector2 wp1XZ = new Vector2(currentPos.x, currentPos.z) + headingXZ * climboutDist;
            Vector3 wp1Pos = new Vector3(wp1XZ.x, wp1Y, wp1XZ.y);

            Vector2 landingXZ = new Vector2(origLandingTarget.x, origLandingTarget.z);
            Vector2 wp4XZ = landingXZ - headingXZ * approachDistM;
            float wp4GlideslopeY = effectiveRunwayY + approachDistM * GlideslopeTan;
            Vector3 wp4Pos = new Vector3(wp4XZ.x, wp4GlideslopeY, wp4XZ.y);

            Vector2 wp3XZ = wp4XZ + sideSignXZ * patternWidth;
            float wp3Y = wp4GlideslopeY - 25f;
            Vector3 wp3Pos = new Vector3(wp3XZ.x, wp3Y, wp3XZ.y);

            Vector2 wp2XZ = wp1XZ + sideSignXZ * patternWidth;
            Vector3 wp2Pos = new Vector3(wp2XZ.x, wp1Y, wp2XZ.y);

            return new GoAroundState
            {
                IsVanilla = isVanilla,
                AttemptNumber = attemptNumber,
                IsMaxAttemptGoAround = isMaxAttempt,
                Stage = GoAroundWaypointStage.ToWaypoint1Climbout,
                Pattern = pattern,
                TargetRunwayGroup = runwayGroup,
                HeadingXZ = headingXZ,
                SideSignXZ = sideSignXZ,
                PatternWidth = patternWidth,
                ClimboutDistance = climboutDist,
                ApproachDistanceM = approachDistM,
                RunwayAltitudeY = effectiveRunwayY,
                OriginalLandingTarget = origLandingTarget,
                SavedTargetPos0 = vehicleData.m_targetPos0,
                SavedTargetPos1 = vehicleData.m_targetPos1,
                Waypoint1Pos = wp1Pos,
                Waypoint2Pos = wp2Pos,
                Waypoint3Pos = wp3Pos,
                Waypoint4Pos = wp4Pos,
                ElapsedSeconds = 0f
            };
        }

        private static void SetGoAroundWaypointTargets(ref Vehicle vehicleData, ref GoAroundState ga)
        {
            Vector3 activeWp;
            switch (ga.Stage)
            {
                case GoAroundWaypointStage.ToWaypoint1Climbout:
                    activeWp = ga.Waypoint1Pos;
                    break;
                case GoAroundWaypointStage.ToWaypoint2AbeamTurn:
                    activeWp = ga.Waypoint2Pos;
                    break;
                case GoAroundWaypointStage.ToWaypoint3DownwindAbeam:
                    activeWp = ga.Waypoint3Pos;
                    break;
                default:
                    activeWp = ga.IsMaxAttemptGoAround
                        ? GetMaxGoAroundReservationPoint(ref ga)
                        : ga.Waypoint4Pos;
                    break;
            }

            float w0 = ga.SavedTargetPos0.w > 0.01f ? ga.SavedTargetPos0.w : vehicleData.m_targetPos0.w;
            float w1 = ga.SavedTargetPos1.w > 0.01f ? ga.SavedTargetPos1.w : w0;
            vehicleData.m_targetPos0 = new Vector4(activeWp.x, activeWp.y, activeWp.z, w0);
            vehicleData.m_targetPos1 = new Vector4(activeWp.x, activeWp.y, activeWp.z, w1);
        }

        private static Vector3 GetMaxGoAroundReservationPoint(ref GoAroundState ga)
        {
            return Vector3.Lerp(ga.Waypoint4Pos, ga.OriginalLandingTarget, 0.25f);
        }

        private static string FormatGoAroundLogLabel(GoAroundState ga)
        {
            int maxGoArounds = Mathf.Clamp(HoldShortConfig.Instance.MaxGoAroundAttempts, 1, 5);
            return ga.IsMaxAttemptGoAround
                ? string.Format("(Go Around #{0}/{1} - Max Go Arounds!)", ga.AttemptNumber, maxGoArounds)
                : string.Format("(Go Around #{0}/{1})", ga.AttemptNumber, maxGoArounds);
        }

        private static void BeginGoAround(ushort vehicleID, ref Vehicle vehicleData, ref Vehicle.Frame frameData,
            Vector3 currentPos, int runwayGroup, float runwayAltitudeY, HoldShortConfig cfg, bool logEnabled,
            string denyReason, ushort priorityAircraftID,
            bool isVanilla = false, Vector3? vanillaTargetPoint = null)
        {
            if (!isVanilla)
            {
                PopulateRunwayAndCrossingGroups(runwayGroup, _scratchGroups);
                LogClearanceDeniedOnce(vehicleID, "Landing", _scratchGroups, denyReason, true, logEnabled);
                ReleaseRunwayLockForVehicle(vehicleID, "go around initiated", true, false, false, logEnabled);
            }

            ReleaseCrossingReservationForVehicle(vehicleID, "go around initiated", logEnabled);

            int count = _goAroundCount.TryGetValue(vehicleID, out int prevCount) ? prevCount + 1 : 1;
            _goAroundCount[vehicleID] = count;
            int maxGoArounds = Mathf.Clamp(cfg.MaxGoAroundAttempts, 1, 5);
            bool isMaxAttempt = !isVanilla && count >= maxGoArounds;

            int goAroundEp = StartNewEpisode(vehicleID);

            ClearAllHoldsForAircraft(vehicleID);
            _landingVehicles.Remove(vehicleID);
            _rolloutOrExitVehicles.Remove(vehicleID);
            _committedRollingVehicles.Remove(vehicleID);

            vehicleData.m_flags &= ~Vehicle.Flags.Landing;
            vehicleData.m_flags &= ~Vehicle.Flags.TakingOff;
            vehicleData.m_flags |= Vehicle.Flags.Flying;

            GoAroundState ga = BuildGoAroundWaypoints(
                vehicleID, ref vehicleData, ref frameData, currentPos,
                runwayGroup, runwayAltitudeY, cfg, isVanilla, vanillaTargetPoint, count, isMaxAttempt);
            SetGoAroundWaypointTargets(ref vehicleData, ref ga);
            _goingAroundPlanes[vehicleID] = ga;

            if (logEnabled)
            {
                if (isVanilla)
                {
                    LogVanillaGoAroundActionOnce(vehicleID, ActVanillaConflictGoAround, count, true,
                        string.Format("Aircraft #{0} Going Around (#{1}/{2}) - Traffic [Aircraft #{3}] ({4} pattern, width={5:F0}m, climb={6:F0}m, Waypoint #4 ({7:F1}, {8:F1}, {9:F1})).",
                            vehicleID, count, maxGoArounds, priorityAircraftID,
                            ga.Pattern == GoAroundPatternType.RightHand ? "Right" : "Left",
                            ga.PatternWidth, ga.ClimboutDistance, ga.Waypoint4Pos.x, ga.Waypoint4Pos.y, ga.Waypoint4Pos.z));
                }
                else
                {
                    LogOncePerEpisode(vehicleID, goAroundEp, ActGoAroundStart, false, true,
                        string.Format("Aircraft #{0} Starting {1} Go Around (#{2}/{3}) width={4:F0}m, climb={5:F0}m @ 12 deg, Waypoint #1 ({6:F1}, {7:F1}, {8:F1}).",
                            vehicleID, ga.Pattern == GoAroundPatternType.RightHand ? "Right" : "Left",
                            count, maxGoArounds, ga.PatternWidth, ga.ClimboutDistance, ga.Waypoint1Pos.x, ga.Waypoint1Pos.y, ga.Waypoint1Pos.z));
                }
            }
        }

        private static void CompleteGoAroundAndReenterApproach(
            ushort vehicleID, ref Vehicle vehicleData, ref GoAroundState ga, bool logEnabled)
        {
            _goingAroundPlanes.Remove(vehicleID);

            if (HasNonZeroTargetXYZ(ga.SavedTargetPos0))
            {
                vehicleData.m_targetPos0 = ga.SavedTargetPos0;
            }
            if (HasNonZeroTargetXYZ(ga.SavedTargetPos1))
            {
                vehicleData.m_targetPos1 = ga.SavedTargetPos1;
            }
            vehicleData.m_flags |= Vehicle.Flags.Landing;
            vehicleData.m_flags &= ~Vehicle.Flags.TakingOff;
            vehicleData.m_flags |= Vehicle.Flags.Flying;

            _aircraftCycle[vehicleID] = CyclePhase.Landing;
            BumpCycleSeq(vehicleID);

            int epSeq = EnsureEpisode(vehicleID);
            string wp4Message = string.Format("Aircraft #{0} {1} Reached Waypoint #4 ({2:F1}, {3:F1}, {4:F1}) glideslope entry, handing back to landing approach",
                vehicleID, FormatGoAroundLogLabel(ga), ga.Waypoint4Pos.x, ga.Waypoint4Pos.y, ga.Waypoint4Pos.z);
            if (ga.IsVanilla)
            {
                LogVanillaGoAroundActionOnce(vehicleID, ActGoAroundWp4, ga.AttemptNumber, logEnabled, wp4Message);
            }
            else
            {
                LogOncePerEpisode(vehicleID, epSeq, ActGoAroundWp4, false, logEnabled, wp4Message);
            }
        }

        private static void ReleaseMaxGoAroundToGameAI(
            ushort vehicleID, ref Vehicle vehicleData, ref GoAroundState ga, bool logEnabled)
        {
            CompleteGoAroundAndReenterApproach(vehicleID, ref vehicleData, ref ga, logEnabled);
            if (_releasedMaxGoAroundVehicles.Add(vehicleID))
            {
                LogOncePerCycle(vehicleID, ActForcedLanding, false, logEnabled,
                    string.Format("Aircraft #{0} Forced Landing after maximum go-around attempts", vehicleID));
            }
        }

        private static void UpdateGoAroundWaypoints(
            ushort vehicleID, ref Vehicle vehicleData, Vector3 currentPos, bool logEnabled)
        {
            if (!_goingAroundPlanes.TryGetValue(vehicleID, out GoAroundState ga)) return;

            float dt = Time.fixedDeltaTime > 0.0001f ? Mathf.Min(Time.fixedDeltaTime, 0.25f) : 0.02f;
            ga.ElapsedSeconds += dt;

            if (ga.ElapsedSeconds >= MaxGoAroundTotalDurationSeconds)
            {
                if (ga.IsMaxAttemptGoAround)
                {
                    ReleaseMaxGoAroundToGameAI(vehicleID, ref vehicleData, ref ga, logEnabled);
                    return;
                }
                CompleteGoAroundAndReenterApproach(vehicleID, ref vehicleData, ref ga, logEnabled);
                return;
            }

            vehicleData.m_flags &= ~Vehicle.Flags.Landing;
            vehicleData.m_flags &= ~Vehicle.Flags.TakingOff;
            vehicleData.m_flags |= Vehicle.Flags.Flying;

            float dynamicRadius = Mathf.Max(WaypointArrivalRadiusMeters, ga.PatternWidth * 0.35f);
            float dynamicRadiusSqr = dynamicRadius * dynamicRadius;
            Vector2 curXZ = new Vector2(currentPos.x, currentPos.z);
            int epSeq = EnsureEpisode(vehicleID);

            if (ga.Stage == GoAroundWaypointStage.ToWaypoint1Climbout)
            {
                Vector2 wp1XZ = new Vector2(ga.Waypoint1Pos.x, ga.Waypoint1Pos.z);
                float dx = wp1XZ.x - curXZ.x;
                float dz = wp1XZ.y - curXZ.y;
                float distSqr = dx * dx + dz * dz;
                float alongPastWp1 = (curXZ.x - wp1XZ.x) * ga.HeadingXZ.x + (curXZ.y - wp1XZ.y) * ga.HeadingXZ.y;

                float wp1Radius = Mathf.Max(WaypointArrivalRadiusMeters, 25f);
                bool passedWp1 = alongPastWp1 >= 0f && distSqr <= dynamicRadiusSqr;
                if (distSqr <= wp1Radius * wp1Radius || passedWp1)
                {
                    ga.Stage = GoAroundWaypointStage.ToWaypoint2AbeamTurn;
                    string message = string.Format("Aircraft #{0} {1} Reached Waypoint #1, targeting Waypoint #2 ({2:F1}, {3:F1}, {4:F1})",
                        vehicleID, FormatGoAroundLogLabel(ga), ga.Waypoint2Pos.x, ga.Waypoint2Pos.y, ga.Waypoint2Pos.z);
                    if (ga.IsVanilla)
                    {
                        LogVanillaGoAroundActionOnce(vehicleID, ActGoAroundWp1, ga.AttemptNumber, logEnabled, message);
                    }
                    else
                    {
                        LogOncePerEpisode(vehicleID, epSeq, ActGoAroundWp1, false, logEnabled, message);
                    }
                }
            }
            else if (ga.Stage == GoAroundWaypointStage.ToWaypoint2AbeamTurn)
            {
                Vector2 wp2XZ = new Vector2(ga.Waypoint2Pos.x, ga.Waypoint2Pos.z);
                float dx = wp2XZ.x - curXZ.x;
                float dz = wp2XZ.y - curXZ.y;
                float distSqr = dx * dx + dz * dz;
                float alongPastWp2 = (curXZ.x - wp2XZ.x) * ga.SideSignXZ.x + (curXZ.y - wp2XZ.y) * ga.SideSignXZ.y;

                if (distSqr <= dynamicRadiusSqr || alongPastWp2 >= dynamicRadius * 0.5f)
                {
                    ga.Stage = GoAroundWaypointStage.ToWaypoint3DownwindAbeam;
                    string message = string.Format("Aircraft #{0} {1} Reached Waypoint #2, targeting Waypoint #3 ({2:F1}, {3:F1}, {4:F1})",
                        vehicleID, FormatGoAroundLogLabel(ga), ga.Waypoint3Pos.x, ga.Waypoint3Pos.y, ga.Waypoint3Pos.z);
                    if (ga.IsVanilla)
                    {
                        LogVanillaGoAroundActionOnce(vehicleID, ActGoAroundWp2, ga.AttemptNumber, logEnabled, message);
                    }
                    else
                    {
                        LogOncePerEpisode(vehicleID, epSeq, ActGoAroundWp2, false, logEnabled, message);
                    }
                }
            }
            else if (ga.Stage == GoAroundWaypointStage.ToWaypoint3DownwindAbeam)
            {
                Vector2 wp3XZ = new Vector2(ga.Waypoint3Pos.x, ga.Waypoint3Pos.z);
                float dx = wp3XZ.x - curXZ.x;
                float dz = wp3XZ.y - curXZ.y;
                float distSqr = dx * dx + dz * dz;
                float alongPastWp3 = (curXZ.x - wp3XZ.x) * (-ga.HeadingXZ.x) + (curXZ.y - wp3XZ.y) * (-ga.HeadingXZ.y);

                if (distSqr <= dynamicRadiusSqr || alongPastWp3 >= 0f)
                {
                    ga.Stage = GoAroundWaypointStage.ToWaypoint4GlideslopeFinal;
                    string message = string.Format("Aircraft #{0} {1} Reached Waypoint #3, targeting Waypoint #4 ({2:F1}, {3:F1}, {4:F1})",
                        vehicleID, FormatGoAroundLogLabel(ga), ga.Waypoint4Pos.x, ga.Waypoint4Pos.y, ga.Waypoint4Pos.z);
                    if (ga.IsVanilla)
                    {
                        LogVanillaGoAroundActionOnce(vehicleID, ActGoAroundWp3, ga.AttemptNumber, logEnabled, message);
                    }
                    else
                    {
                        LogOncePerEpisode(vehicleID, epSeq, ActGoAroundWp3, false, logEnabled, message);
                    }
                }
            }
            else
            {
                Vector3 reservationPoint = ga.IsMaxAttemptGoAround
                    ? GetMaxGoAroundReservationPoint(ref ga)
                    : ga.Waypoint4Pos;
                Vector2 reservationPointXZ = new Vector2(reservationPoint.x, reservationPoint.z);
                float dx = reservationPointXZ.x - curXZ.x;
                float dz = reservationPointXZ.y - curXZ.y;
                float distSqr = dx * dx + dz * dz;
                float captureRadius = ga.IsMaxAttemptGoAround
                    ? dynamicRadius
                    : Mathf.Max(220f, dynamicRadius);
                float alongPastReservationPoint = (curXZ.x - reservationPointXZ.x) * ga.HeadingXZ.x + (curXZ.y - reservationPointXZ.y) * ga.HeadingXZ.y;

                if (distSqr <= captureRadius * captureRadius || alongPastReservationPoint >= 0f)
                {
                    if (ga.IsMaxAttemptGoAround)
                    {
                        ReleaseMaxGoAroundToGameAI(vehicleID, ref vehicleData, ref ga, logEnabled);
                        return;
                    }
                    CompleteGoAroundAndReenterApproach(vehicleID, ref vehicleData, ref ga, logEnabled);
                    return;
                }
            }

            SetGoAroundWaypointTargets(ref vehicleData, ref ga);
            _goingAroundPlanes[vehicleID] = ga;
        }

        private static bool TryEvaluateVanillaAirportGoAround(
            ushort vehicleID, ref Vehicle vehicleData, ref Vehicle.Frame frameData,
            Vector3 livePos, HoldShortConfig cfg, bool logEnabled)
        {
            if (!HoldShortConfig.EffectiveVanillaGoAroundsEnabled) return false;
            if (!IsWithinPlayableMapBounds(livePos.x, livePos.z)) return false;

            if (!TryGetLandingTargetPoint(ref vehicleData, out Vector3 targetPt)) return false;
            if (!IsWithinPlayableMapBounds(targetPt.x, targetPt.z)) return false;
            if (HoldShortManager.GetAirportParkId(targetPt) != 0) return false;

            float targetRunwayY = ResolveVanillaTargetRunwayY(ref vehicleData, livePos);
            float agl = livePos.y - targetRunwayY;

            if (agl < VanillaMinCheckAgl || agl > VanillaMaxCheckAgl) return false;

            LogVanillaActionOnce(vehicleID, ActVanillaDetect, logEnabled,
                string.Format("Aircraft #{0} Monitoring landing corridor at vanilla airport (AGL {1:F1}m) near ({2:F1}, {3:F1}, {4:F1})",
                    vehicleID, agl, targetPt.x, targetPt.y, targetPt.z));

            Vector2 dirXZ = Vector2.zero;
            float vSqr = frameData.m_velocity.x * frameData.m_velocity.x + frameData.m_velocity.z * frameData.m_velocity.z;
            if (vSqr > 0.04f)
            {
                float inv = 1f / Mathf.Sqrt(vSqr);
                dirXZ = new Vector2(frameData.m_velocity.x * inv, frameData.m_velocity.z * inv);
            }
            else
            {
                Vector3 fwd = frameData.m_rotation * Vector3.forward;
                float fSqr = fwd.x * fwd.x + fwd.z * fwd.z;
                if (fSqr <= 0.001f) return false;
                float inv = 1f / Mathf.Sqrt(fSqr);
                dirXZ = new Vector2(fwd.x * inv, fwd.z * inv);
            }

            int priorCount = _goAroundCount.TryGetValue(vehicleID, out int gc) ? gc : 0;
            int maxGoArounds = Mathf.Clamp(cfg.MaxGoAroundAttempts, 1, 5);
            if (priorCount >= maxGoArounds)
            {
                LogVanillaActionOnce(vehicleID, ActForcedLanding, logEnabled,
                    string.Format("Aircraft #{0} Forced Landing after maximum go-around attempts ({1}/{2})",
                        vehicleID, priorCount, maxGoArounds));
                return false;
            }

            float detectionRange = Mathf.Clamp(cfg.VanillaGoAroundDetectionRange, 200f, 1200f);
            ushort conflictId = FindConflictingVanillaRunwayAircraft(vehicleID, livePos, dirXZ, detectionRange);

            if (conflictId != 0)
            {
                BeginGoAround(vehicleID, ref vehicleData, ref frameData, livePos, -1, targetRunwayY, cfg, logEnabled,
                    "conflicting vanilla corridor traffic", conflictId, true, targetPt);
                return true;
            }

            if (Mathf.Abs(agl - VanillaTriggerAglTarget) <= 12f)
            {
                LogVanillaActionOnce(vehicleID, ActVanillaClear, logEnabled,
                    string.Format("Aircraft #{0} Corridor clear to land at vanilla airport near ({1:F1}, {2:F1}, {3:F1})",
                        vehicleID, targetPt.x, targetPt.y, targetPt.z));
            }

            return false;
        }

        private static void EvaluateReservationReleaseInOrder(
            ushort vehicleID, Vector3 livePos, Vector3 velocity, int runwayGroup,
            bool hasTakingOffFlag, bool hasLandingFlag, bool wasInLandingCycle,
            CyclePhase currentPhase, bool logEnabled)
        {
            EvaluateCrossingReservationRelease(
                vehicleID, livePos, hasTakingOffFlag, hasLandingFlag, wasInLandingCycle, logEnabled);

            if (hasTakingOffFlag && currentPhase == CyclePhase.Takeoff)
            {
                if (_departedTakeoffVehicles.Add(vehicleID))
                {
                    LogWheelsUpOnce(vehicleID, logEnabled);
                }
                StopTrackingAfterWheelsUp(vehicleID);
            }

            bool canReleaseInCycle;
            lock (_reservationLock)
            {
                canReleaseInCycle = OwnsActiveCycleReservationLocked(vehicleID);
            }
            if (!canReleaseInCycle) return;

            int trackedGroup = ResolveTrackedPrimaryRunway(vehicleID, livePos);
            if (trackedGroup < 0) trackedGroup = runwayGroup;

            bool hasIntersection = trackedGroup >= 0 &&
                                   trackedGroup < HoldShortManager.MappedRunways.Count &&
                                   HoldShortManager.MappedRunways[trackedGroup].HasIntersection;

            if (hasIntersection)
            {
                if (EvaluatePassedFinalIntersection(vehicleID, livePos, velocity, out int interRunwayGrp))
                {
                    int rGrp = interRunwayGrp >= 0 ? interRunwayGrp : trackedGroup;
                    ReleaseRunwayLockForVehicle(vehicleID,
                        string.Format("passed final intersection on Runway #{0}", rGrp + 1),
                        true, hasTakingOffFlag, false, logEnabled);
                    return;
                }

                if (hasTakingOffFlag && currentPhase == CyclePhase.Takeoff)
                {
                    ReleaseRunwayLockForVehicle(vehicleID, "taking off flag set (wheels up)", true, true, true, logEnabled);
                }
                else if (wasInLandingCycle && !hasLandingFlag)
                {
                    ReleaseRunwayLockForVehicle(vehicleID, "landing flag cleared", true, false, false, logEnabled);
                }
                return;
            }

            if (EvaluatePassedMidpointOnSingleRunway(vehicleID, livePos, out int midRunwayGrp))
            {
                ReleaseRunwayLockForVehicle(vehicleID,
                    string.Format("passed 1/2 midpoint of single Runway #{0}", midRunwayGrp + 1),
                    true, hasTakingOffFlag, false, logEnabled);
                return;
            }

            if (hasTakingOffFlag && currentPhase == CyclePhase.Takeoff)
            {
                ReleaseRunwayLockForVehicle(vehicleID, "taking off flag set (wheels up)", true, true, true, logEnabled);
            }
            else if (wasInLandingCycle && !hasLandingFlag)
            {
                ReleaseRunwayLockForVehicle(vehicleID, "landing flag cleared", true, false, false, logEnabled);
            }
        }

        public static bool SimulationStepPrefix(ushort vehicleID, ref Vehicle vehicleData, ref Vehicle.Frame frameData, ushort leaderID, ref Vehicle leaderData, int lodPhysics)
        {
            if (!_activeStepVehicles.Add(vehicleID))
            {
                if (_hasAnyActiveHolds && _holdAnchors.TryGetValue(vehicleID, out Vector3 reentrantAnchor) && IsInActiveHoldState(vehicleID))
                {
                    Quaternion reentrantRot = _holdHeadings.TryGetValue(vehicleID, out Quaternion savedRot)
                        ? savedRot
                        : frameData.m_rotation;
                    WriteStoppedFrameState(ref vehicleData, ref frameData, reentrantAnchor, reentrantRot);
                }
                return !_waitingVehicles.Contains(vehicleID);
            }

            try
            {
                HoldShortConfig cfg = HoldShortConfig.Instance;
                if (!cfg.EnableMod) return true;

                bool logEnabled = cfg.EnableDebugLogging;
                float nowRealtime = Time.realtimeSinceStartup;
                int currentFrame = SimulationManager.instance != null ? (int)SimulationManager.instance.m_currentFrameIndex : 0;
                if (currentFrame != _lastSnapshotRefreshFrame)
                {
                    _lastSnapshotRefreshFrame = currentFrame;
                    HoldShortManager.RefreshVehicleSnapshots();
                    AuditReservationsAndStaleTakeoffs(nowRealtime, logEnabled);
                }

                if (EvaluatePerVehicleHoldAudit(vehicleID, nowRealtime, logEnabled))
                {
                    return true;
                }

                bool isTrackedGoAround = _goingAroundPlanes.ContainsKey(vehicleID);

                if (!CanProcessGroundOrRollout(vehicleData.m_flags))
                {
                    if (HasActiveReservation(vehicleID))
                    {
                        ReleaseRunwayLockForVehicle(vehicleID, "vehicle despawned or removed", true, false, false, logEnabled);
                    }
                    ScrubAircraftFromMod(vehicleID, true);
                    return true;
                }

                VehicleAI selfAi = vehicleData.Info?.m_vehicleAI;
                if (!IsTargetPlaneAI(selfAi)) return true;

                Vector3 livePos = _holdAnchors.TryGetValue(vehicleID, out Vector3 existingAnchor) && IsInActiveHoldState(vehicleID)
                    ? existingAnchor
                    : (frameData.m_position.sqrMagnitude > 0.01f ? frameData.m_position : vehicleData.GetLastFramePosition());

                if (_holdAnchors.TryGetValue(vehicleID, out Vector3 activeAnchor) && IsInActiveHoldState(vehicleID))
                {
                    Quaternion anchorRot = _holdHeadings.TryGetValue(vehicleID, out Quaternion savedAnchorRot)
                        ? savedAnchorRot
                        : frameData.m_rotation;
                    _holdHeadings[vehicleID] = anchorRot;
                    WriteStoppedFrameState(ref vehicleData, ref frameData, activeAnchor, anchorRot);
                    livePos = activeAnchor;
                }

                bool hasLandingFlag = (vehicleData.m_flags & Vehicle.Flags.Landing) != 0;
                bool hasTakingOffFlag = (vehicleData.m_flags & Vehicle.Flags.TakingOff) != 0;
                bool hasFlyingFlag = (vehicleData.m_flags & Vehicle.Flags.Flying) != 0;

                AircraftOriginKind origin = ClassifyAircraftOrigin(
                    vehicleID, ref vehicleData, livePos, hasLandingFlag, hasTakingOffFlag, hasFlyingFlag, isTrackedGoAround);

                if (origin == AircraftOriginKind.Ignored)
                {
                    return true;
                }

                bool isDlcPlane = origin == AircraftOriginKind.Dlc;

                if (_releasedMaxGoAroundVehicles.Contains(vehicleID))
                {
                    if (hasLandingFlag)
                    {
                        return true;
                    }
                    _releasedMaxGoAroundVehicles.Remove(vehicleID);
                }

                if (logEnabled)
                {
                    string categoryLabel = GetAircraftCategoryLabel(selfAi);
                    if (!isDlcPlane)
                    {
                        string vState = hasLandingFlag
                            ? "Approaching vanilla airport"
                            : "At vanilla/external facility";
                        LogDetectedAircraftOnce(vehicleID, true, true,
                            string.Format("Aircraft #{0} Detected {1} {2} position {3:F1},{4:F1},{5:F1}",
                                vehicleID, categoryLabel, vState, livePos.x, livePos.y, livePos.z));
                    }
                    else
                    {
                        int glideRunway = HoldShortManager.FindNearestRunwayGroup(livePos, 2500f);
                        string stateLabel = hasLandingFlag
                            ? (glideRunway >= 0 ? string.Format("On glidepath for runway #{0}", glideRunway + 1) : "On glidepath for DLC airport")
                            : (_landingOriginVehicles.Contains(vehicleID)
                                ? "Arrived from landing and servicing at DLC airport"
                                : (!hasTakingOffFlag && !hasFlyingFlag ? "Spawned at DLC Gate" : "Operating at DLC airport"));
                        LogDetectedAircraftOnce(vehicleID, false, true,
                            string.Format("Aircraft #{0} Detected {1} {2} position {3:F1},{4:F1},{5:F1}",
                                vehicleID, categoryLabel, stateLabel, livePos.x, livePos.y, livePos.z));
                    }
                }

                if (isTrackedGoAround)
                {
                    GoAroundState activeGa = _goingAroundPlanes[vehicleID];
                    bool allowPattern = activeGa.IsVanilla
                        ? HoldShortConfig.EffectiveVanillaGoAroundsEnabled
                        : HoldShortConfig.EffectiveGoAroundsEnabled;

                    if (allowPattern)
                    {
                        UpdateGoAroundWaypoints(vehicleID, ref vehicleData, livePos, logEnabled);
                    }
                    else
                    {
                        CompleteGoAroundAndReenterApproach(vehicleID, ref vehicleData, ref activeGa, logEnabled);
                    }
                    return true;
                }

                if (!isDlcPlane)
                {
                    if (hasLandingFlag && hasFlyingFlag)
                    {
                        TryEvaluateVanillaAirportGoAround(vehicleID, ref vehicleData, ref frameData, livePos, cfg, logEnabled);
                    }
                    return true;
                }

                CyclePhase currentPhase = GetCurrentCyclePhase(vehicleID);
                int runwayGroup = ResolveDirectionalRunwayGroup(
                    vehicleID, ref vehicleData, ref frameData, livePos, RunwayCenterlineHalfWidth,
                    hasLandingFlag, hasTakingOffFlag, currentPhase);
                bool alreadyOnRunway = runwayGroup >= 0;
                bool isStationaryAnchored = _holdAnchors.ContainsKey(vehicleID);
                bool deniedTakeoffHoldActive = IsHeldForDeniedTakeoff(vehicleID);
                bool markerHoldActive = _holdingAtMarker.Contains(vehicleID);
                float speed = isStationaryAnchored ? 0f : frameData.m_velocity.magnitude;

                if (deniedTakeoffHoldActive)
                {
                    _committedRollingVehicles.Remove(vehicleID);
                    _activelyTakingOff.Remove(vehicleID);
                }

                bool landingIntentActive = hasLandingFlag && currentPhase != CyclePhase.Takeoff;
                if (landingIntentActive)
                {
                    _landingVehicles.Add(vehicleID);
                    _rolloutOrExitVehicles.Add(vehicleID);
                }

                bool isInsideDlcAirport = HoldShortManager.GetAirportParkId(livePos) != 0;
                bool mayHaveReachedGate = currentPhase == CyclePhase.Landing ||
                                          _landingVehicles.Contains(vehicleID) ||
                                          _rolloutOrExitVehicles.Contains(vehicleID) ||
                                          _landingOriginVehicles.Contains(vehicleID);
                bool stationaryAwayFromRunway = !hasLandingFlag &&
                                                !hasFlyingFlag &&
                                                !alreadyOnRunway &&
                                                !markerHoldActive &&
                                                isInsideDlcAirport &&
                                                speed <= StopAnchorSpeedThreshold &&
                                                HoldShortManager.FindNearestRunwayGroup(
                                                    livePos, RunwayCenterlineHalfWidth + 72f) < 0;
                bool landedAircraftReadyForNewCycle = false;
                if (mayHaveReachedGate && stationaryAwayFromRunway)
                {
                    if (!_landedStationarySince.TryGetValue(vehicleID, out float stationarySince))
                    {
                        stationarySince = nowRealtime;
                        _landedStationarySince[vehicleID] = stationarySince;
                    }
                    landedAircraftReadyForNewCycle = nowRealtime - stationarySince >= LandedGateStopSeconds;
                }
                else
                {
                    _landedStationarySince.Remove(vehicleID);
                }

                bool wasInLandingCycle = currentPhase == CyclePhase.Landing || _landingVehicles.Contains(vehicleID);

                if (wasInLandingCycle && !hasLandingFlag)
                {
                    _landingVehicles.Remove(vehicleID);
                    _committedRollingVehicles.Remove(vehicleID);
                    ClearAllHoldsForAircraft(vehicleID);
                    if (!_crossingHoldFromPrimaryRunway.Contains(vehicleID) &&
                        !_crossingHoldFromMarker.Contains(vehicleID))
                    {
                        ReleaseCrossingReservationForVehicle(vehicleID, "landing flag cleared", logEnabled);
                    }
                    if (alreadyOnRunway || speed > MaxTaxiSpeed)
                    {
                        _rolloutOrExitVehicles.Add(vehicleID);
                    }
                }

                bool isLandingCycleActive = (GetCurrentCyclePhase(vehicleID) == CyclePhase.Landing) ||
                                            _landingVehicles.Contains(vehicleID) ||
                                            _rolloutOrExitVehicles.Contains(vehicleID) ||
                                            hasLandingFlag;

                bool hasActiveMarkerEpisode = _markerEpisodes.TryGetValue(vehicleID, out MarkerEpisodeState activeEp) &&
                                              activeEp.EpisodeActive &&
                                              !activeEp.EpisodeCompleted;

                currentPhase = GetCurrentCyclePhase(vehicleID);

                if (hasActiveMarkerEpisode && !isLandingCycleActive &&
                    !hasLandingFlag && !hasTakingOffFlag && !hasFlyingFlag &&
                    HoldShortManager.IsEnteredEntryTaxiwaySegment(
                        ref vehicleData, livePos, out int crossingEntryRunwayGroup, out _))
                {
                    int pendingRunway = FindTakeoffRunwayGroup(livePos, crossingEntryRunwayGroup, runwayGroup,
                        hasLandingFlag, isLandingCycleActive);
                    if (pendingRunway >= 0)
                    {
                        _pendingTakeoffRunwayGroup[vehicleID] = pendingRunway;
                    }
                }

                if (!_intersectionProgress.ContainsKey(vehicleID))
                {
                    int initGrp = ResolveTrackedPrimaryRunway(vehicleID, livePos);
                    if (initGrp >= 0 && HasActiveReservation(vehicleID))
                    {
                        InitializeIntersectionTracking(vehicleID, initGrp);
                    }
                }

                EvaluateReservationReleaseInOrder(
                    vehicleID, livePos, frameData.m_velocity, runwayGroup,
                    hasTakingOffFlag, hasLandingFlag, wasInLandingCycle,
                    currentPhase, logEnabled);

                if (wasInLandingCycle && !hasLandingFlag && _rolloutOrExitVehicles.Contains(vehicleID) && !alreadyOnRunway && speed <= MaxTaxiSpeed)
                {
                    _rolloutOrExitVehicles.Remove(vehicleID);
                    int exitGroup = _landingReservedRunway.TryGetValue(vehicleID, out int lr) && lr >= 0
                        ? lr
                        : (_aircraftPrimaryRunway.TryGetValue(vehicleID, out int pr) && pr >= 0 ? pr : -1);
                    LogLandingExitOnce(vehicleID, exitGroup, logEnabled);
                    _landingVehicles.Remove(vehicleID);
                }

                if (landedAircraftReadyForNewCycle)
                {
                    PrepareFreshCycleState(vehicleID, CyclePhase.None, -1);
                }

                bool alreadyUsedReservationThisCycle;
                lock (_reservationLock)
                {
                    alreadyUsedReservationThisCycle = HasReservedInCurrentCycleLocked(vehicleID) || HasReleasedInCurrentCycleLocked(vehicleID);
                }

                // 1. LANDING CYCLE
                if (cfg.EnableRunwayReservations &&
                    landingIntentActive &&
                    isInsideDlcAirport &&
                    !alreadyUsedReservationThisCycle &&
                    !_activelyTakingOff.Contains(vehicleID) &&
                    !_committedRollingVehicles.Contains(vehicleID))
                {
                    int approachRunwayGroup = ResolveLandingRunwayGroup(ref vehicleData, livePos, runwayGroup);
                    if (approachRunwayGroup >= 0)
                    {
                        float runwayAltY = GetRunwayAltitudeY(approachRunwayGroup, livePos);
                        int maxGoArounds = Mathf.Clamp(cfg.MaxGoAroundAttempts, 1, 5);
                        int attemptsSoFar = _goAroundCount.TryGetValue(vehicleID, out int gaCnt) ? gaCnt : 0;

                        BeginCycle(vehicleID, CyclePhase.Landing, approachRunwayGroup);
                        string denyReason;

                        if (TryReserveRunwayForLanding(vehicleID, approachRunwayGroup, livePos, logEnabled, out denyReason))
                        {
                            _landingVehicles.Add(vehicleID);
                            _rolloutOrExitVehicles.Add(vehicleID);
                            return true;
                        }
                        else if (attemptsSoFar >= maxGoArounds)
                        {
                            if (_releasedMaxGoAroundVehicles.Add(vehicleID))
                            {
                                LogOncePerCycle(vehicleID, ActForcedLanding, false, logEnabled,
                                    string.Format("Aircraft #{0} Forced Landing after maximum go-around attempts ({1}/{2})",
                                        vehicleID, attemptsSoFar, maxGoArounds));
                            }
                            HandBackToGameAI(vehicleID);
                            return true;
                        }
                        else
                        {
                            BeginGoAround(vehicleID, ref vehicleData, ref frameData, livePos, approachRunwayGroup, runwayAltY, cfg, logEnabled,
                                denyReason ?? "runway unavailable", 0, false, null);
                            return true;
                        }
                    }
                }

                isLandingCycleActive = (GetCurrentCyclePhase(vehicleID) == CyclePhase.Landing) ||
                                       _landingVehicles.Contains(vehicleID) ||
                                       _rolloutOrExitVehicles.Contains(vehicleID) ||
                                       hasLandingFlag;

                bool takeoffCycleAlreadyDone = alreadyUsedReservationThisCycle ||
                                               _departedTakeoffVehicles.Contains(vehicleID) ||
                                               isLandingCycleActive;
                int entryTargetRunwayGroup = -1;
                bool enteredEntryTaxiway = !takeoffCycleAlreadyDone &&
                                           !hasLandingFlag && !hasTakingOffFlag && !hasFlyingFlag &&
                                           HoldShortManager.IsEnteredEntryTaxiwaySegment(
                                               ref vehicleData, livePos, out entryTargetRunwayGroup, out _);

                // 2. CROSSING HOLD-SHORT EPISODE AT MARKER (Taxiing aircraft crossing runway)
                hasActiveMarkerEpisode = _markerEpisodes.TryGetValue(vehicleID, out activeEp) &&
                                         activeEp.EpisodeActive &&
                                         !activeEp.EpisodeCompleted;

                bool canStartNewMarkerEpisode =
                    !hasActiveMarkerEpisode &&
                    cfg.EnableTaxiwayCrossingHold &&
                    !alreadyOnRunway &&
                    (!isLandingCycleActive ||
                     (currentPhase == CyclePhase.Landing && !hasLandingFlag &&
                      !hasTakingOffFlag && !hasFlyingFlag &&
                      speed <= MaxTaxiSpeed)) &&
                    !_holdingForTakeoff.Contains(vehicleID) &&
                    !hasLandingFlag &&
                    !hasTakingOffFlag &&
                    !hasFlyingFlag &&
                    !_activelyTakingOff.Contains(vehicleID) &&
                    !_committedRollingVehicles.Contains(vehicleID) &&
                    speed <= MaxTaxiSpeed;

                if (enteredEntryTaxiway && (hasActiveMarkerEpisode || canStartNewMarkerEpisode))
                {
                    int pendingRunway = FindTakeoffRunwayGroup(livePos, entryTargetRunwayGroup, runwayGroup,
                        hasLandingFlag, isLandingCycleActive);
                    if (pendingRunway >= 0)
                    {
                        _pendingTakeoffRunwayGroup[vehicleID] = pendingRunway;
                    }
                }

                if (hasActiveMarkerEpisode || canStartNewMarkerEpisode)
                {
                    int epMarkerIndex;
                    Vector3 epMarkerPos;
                    int epTargetRunway;
                    int epId;

                    if (hasActiveMarkerEpisode)
                    {
                        epMarkerIndex = activeEp.MarkerIndex;
                        epMarkerPos = activeEp.MarkerPos;
                        epTargetRunway = activeEp.TargetRunwayGroup;
                        epId = activeEp.EpisodeId;
                    }
                    else
                    {
                        if (!HoldShortManager.GetNearestHoldShortNode(ref vehicleData, livePos, frameData.m_velocity,
                            out epMarkerIndex, out epMarkerPos, out _))
                        {
                            epMarkerIndex = -1;
                        }

                        if (epMarkerIndex < 0)
                        {
                            goto AfterMarkerEpisode;
                        }

                        epTargetRunway = HoldShortManager.FindNearestRunwayGroup(
                            epMarkerPos, HoldShortManager.MarkerRunwayAssociationMaxDistXZ);
                        epId = StartNewEpisode(vehicleID);
                        activeEp = new MarkerEpisodeState
                        {
                            EpisodeId = epId,
                            MarkerIndex = epMarkerIndex,
                            MarkerPos = epMarkerPos,
                            TargetRunwayGroup = epTargetRunway,
                            EpisodeActive = true,
                            EpisodeCompleted = false,
                            HasEnteredRunway = false,
                            OwnsCrossingReservation = false,
                            LoggedReservationRequest = false,
                            LoggedConflictHold = false,
                            LoggedClearedToCross = false,
                            LoggedCrossingRunway = false
                        };

                        LogOncePerEpisode(vehicleID, epId, ActMarkerProx, false, logEnabled,
                            string.Format("Aircraft #{0} In proximity to hold short marker #{1}",
                                vehicleID, epMarkerIndex));
                    }

                    int runwayNumber = epTargetRunway >= 0 ? epTargetRunway + 1 : 0;

                    if (!activeEp.LoggedReservationRequest)
                    {
                        activeEp.LoggedReservationRequest = true;
                        LogOncePerEpisode(vehicleID, epId, ActCrossingRequest, false, logEnabled,
                            string.Format("Aircraft #{0} Requesting crossing reservation for runway #{1}",
                                vehicleID, runwayNumber));
                    }

                    bool crossingAcquired = TryClaimOrHoldCrossingReservation(
                        vehicleID, epTargetRunway, true, logEnabled, out ushort currentHolderID);

                    if (!crossingAcquired && !_committedRollingVehicles.Contains(vehicleID))
                    {
                        activeEp.OwnsCrossingReservation = false;
                        _holdingAtMarker.Add(vehicleID);

                        if (!activeEp.LoggedConflictHold)
                        {
                            activeEp.LoggedConflictHold = true;
                            string holderDescription = currentHolderID > 0
                                ? string.Format("{0} Aircraft #{1}", GetCrossingConflictActionLocked(currentHolderID), currentHolderID)
                                : "its existing crossing reservation";
                            LogOncePerEpisode(vehicleID, epId, ActCrossingConflictHold, false, logEnabled,
                                string.Format("Aircraft #{0} Holding short of Runway #{1} for {2}",
                                    vehicleID, runwayNumber, holderDescription));
                        }

                        HoldAircraftInPlace(vehicleID, ref vehicleData, ref frameData, livePos, nowRealtime);

                        _markerEpisodes[vehicleID] = activeEp;
                        return !_waitingVehicles.Contains(vehicleID);
                    }

                    bool ownsProtected = epTargetRunway >= 0 && HoldShortManager.RunwayHasProtectedMarkers(epTargetRunway);
                    activeEp.OwnsCrossingReservation = ownsProtected;
                    HandBackToGameAI(vehicleID);

                    if (ownsProtected && !activeEp.HasEnteredRunway && speed > 0.25f &&
                        (livePos - epMarkerPos).sqrMagnitude >= CrossingCompletionClearDistance * CrossingCompletionClearDistance &&
                        HoldShortManager.FindNearestRunwayGroup(livePos, RunwayCenterlineHalfWidth + 6f) == epTargetRunway)
                    {
                        activeEp.HasEnteredRunway = true;
                    }

                    if (!activeEp.LoggedClearedToCross)
                    {
                        activeEp.LoggedClearedToCross = true;
                        LogOncePerEpisode(vehicleID, epId, ActCrossingClearedToCross, false, logEnabled,
                            string.Format("Aircraft #{0} Cleared to cross runway #{1}",
                                vehicleID, runwayNumber));
                    }

                    if (!ownsProtected)
                    {
                        activeEp.EpisodeCompleted = true;
                        activeEp.EpisodeActive = false;
                        CompleteMarkerCrossingEpisode(vehicleID, epTargetRunway, epId, logEnabled);
                        goto AfterMarkerEpisode;
                    }

                    if (HasTaxiingAircraftCrossedAndClearedRunway(
                        epTargetRunway, livePos, epMarkerPos, activeEp.HasEnteredRunway))
                    {
                        activeEp.EpisodeCompleted = true;
                        activeEp.EpisodeActive = false;
                        CompleteMarkerCrossingEpisode(vehicleID, epTargetRunway, epId, logEnabled);
                        goto AfterMarkerEpisode;
                    }

                    _markerEpisodes[vehicleID] = activeEp;
                    return true;
                }

            AfterMarkerEpisode:
                if (!hasActiveMarkerEpisode)
                {
                    HandBackToGameAI(vehicleID);
                }

                // 3. TAKEOFF CYCLE
                bool stillOwnsReservation;
                lock (_reservationLock)
                {
                    stillOwnsReservation = OwnsActiveCycleReservationLocked(vehicleID);
                }

                if (stillOwnsReservation)
                {
                    ReleaseTakeoffHold(vehicleID);
                    if (alreadyOnRunway && !_committedRollingVehicles.Contains(vehicleID) && !isLandingCycleActive)
                    {
                        int rGrp = runwayGroup >= 0 ? runwayGroup : (_takeoffRunwayGroup.TryGetValue(vehicleID, out int tg) ? tg : -1);
                        CommitToRolling(vehicleID, false, rGrp, livePos, logEnabled);
                    }
                }

                int candidateTakeoffRunway = -1;
                if (!takeoffCycleAlreadyDone)
                {
                    if (_pendingTakeoffRunwayGroup.TryGetValue(vehicleID, out int pendingTakeoffRunway))
                    {
                        candidateTakeoffRunway = pendingTakeoffRunway;
                    }
                    else if (enteredEntryTaxiway)
                    {
                        candidateTakeoffRunway = FindTakeoffRunwayGroup(livePos, entryTargetRunwayGroup, runwayGroup,
                            hasLandingFlag, isLandingCycleActive);
                    }
                    else if (_holdingForTakeoff.Contains(vehicleID) &&
                             _takeoffRunwayGroup.TryGetValue(vehicleID, out int heldTakeoffRunway))
                    {
                        candidateTakeoffRunway = heldTakeoffRunway;
                    }

                    if (candidateTakeoffRunway >= 0)
                    {
                        _takeoffRunwayGroup[vehicleID] = candidateTakeoffRunway;
                    }
                }

                bool isCrossingEpisode = _markerEpisodes.TryGetValue(vehicleID, out MarkerEpisodeState crossingEp) &&
                                         (crossingEp.EpisodeActive || crossingEp.OwnsCrossingReservation) &&
                                         !crossingEp.EpisodeCompleted;

                bool needsTakeoffReservation = !takeoffCycleAlreadyDone &&
                                                cfg.EnableRunwayReservations &&
                                                !isCrossingEpisode &&
                                                candidateTakeoffRunway >= 0 &&
                                                (enteredEntryTaxiway ||
                                                 _pendingTakeoffRunwayGroup.ContainsKey(vehicleID) ||
                                                 _holdingForTakeoff.Contains(vehicleID));

                if (needsTakeoffReservation)
                {
                    BeginCycle(vehicleID, CyclePhase.Takeoff, candidateTakeoffRunway);
                    _pendingTakeoffRunwayGroup.Remove(vehicleID);
                    string denyReason;
                    if (!TryReserveRunwayForTakeoff(vehicleID, candidateTakeoffRunway, livePos, logEnabled, out denyReason))
                    {
                        PopulateRunwayAndCrossingGroups(candidateTakeoffRunway, _scratchGroups);
                        string effectiveReason = denyReason ?? "runway unavailable";
                        LogClearanceDeniedOnce(vehicleID, "Take off", _scratchGroups,
                            effectiveReason, false, logEnabled);

                        bool newlyHoldingForTakeoff = _holdingForTakeoff.Add(vehicleID);
                        _committedRollingVehicles.Remove(vehicleID);
                        _activelyTakingOff.Remove(vehicleID);

                        if (newlyHoldingForTakeoff)
                        {
                            LogOncePerCycle(vehicleID, ActTakeoffHoldShort, false, logEnabled,
                                string.Format("Aircraft #{0} Holding Short of {1} (reason: {2})",
                                    vehicleID, FormatRunwayGroupList(_scratchGroups), effectiveReason));
                        }

                        HoldAircraftInPlace(vehicleID, ref vehicleData, ref frameData, livePos, nowRealtime);
                        return !_waitingVehicles.Contains(vehicleID);
                    }

                    CommitToRolling(vehicleID, false, candidateTakeoffRunway, livePos, logEnabled);
                    return true;
                }
                else
                {
                    if (_holdingForTakeoff.Contains(vehicleID))
                    {
                        HoldAircraftInPlace(vehicleID, ref vehicleData, ref frameData, livePos, nowRealtime);
                        return !_waitingVehicles.Contains(vehicleID);
                    }

                    ReleaseTakeoffHold(vehicleID);
                }

                if (alreadyOnRunway || isLandingCycleActive)
                {
                    ClearAllHoldsForAircraft(vehicleID);
                    return true;
                }
            }
            catch (Exception ex)
            {
                if (HoldShortConfig.Instance.EnableDebugLogging)
                {
                    LogWarningOncePerCycle(vehicleID, ActSimulationStepError, false, true,
                        string.Format("Aircraft #{0} Encountered error in SimulationStepPrefix: {1}", vehicleID, ex));
                }
            }
            finally
            {
                _activeStepVehicles.Remove(vehicleID);
            }

            return true;
        }
    }
}