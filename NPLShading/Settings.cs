using BepInEx.Configuration;
using System;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;

namespace ShaderServant
{
	internal static class Settings
	{
		public static ConfigEntry<int> ReflectionResolution;
		public static ConfigEntry<float> ReflectionRange;
		public static ConfigEntry<string> ReflectionTimeSlicingMode;

		public static void ConfigureSettings()
		{
			BindConfigs();
			ConfigureSettingChangedEvents();
		}

		private static void ConfigureSettingChangedEvents()
		{
			ReflectionResolution.SettingChanged += OnReflectionResolutionOnSettingChanged;
			ReflectionRange.SettingChanged += OnReflectionRangeOnSettingChanged;
			ReflectionTimeSlicingMode.SettingChanged += OnReflectionTimeSlicingModeOnSettingChanged;
		}

		private static void OnReflectionTimeSlicingModeOnSettingChanged(object s, EventArgs e)
		{
			UpdateProbeIfProbeControllerNotNull(probe => probe.timeSlicingMode = (ReflectionProbeTimeSlicingMode)Enum.Parse(typeof(ReflectionProbeTimeSlicingMode), ReflectionTimeSlicingMode.Value));
		}

		private static void OnReflectionRangeOnSettingChanged(object s, EventArgs e)
		{
			UpdateProbeIfProbeControllerNotNull(probe => probe.size = new Vector3(ReflectionRange.Value, ReflectionRange.Value, ReflectionRange.Value));
		}

		private static void OnReflectionResolutionOnSettingChanged(object s, EventArgs e)
		{
			UpdateProbeIfProbeControllerNotNull(probe => probe.resolution = ReflectionResolution.Value);
		}

		private static void UpdateProbeIfProbeControllerNotNull(Action<ReflectionProbe> updateAction)
		{
			if (ReflectionProbeStarterTriggerStopper.instance != null)
				updateAction(ReflectionProbeStarterTriggerStopper.instance.Probe);
		}

		private static void BindConfigs()
		{
			var acceptableValues = new AcceptableValueList<string>(Enum.GetNames(typeof(ReflectionProbeTimeSlicingMode)));

			ReflectionTimeSlicingMode = ShaderServant.Instance.Config.Bind("Reflections",
				"Time Slicing Mode", acceptableValues.AcceptableValues.FirstOrDefault(),
				new ConfigDescription(
					"The refresh mode. This is how the reflections are rendered. NoTimeSlicing is worst performance, quickest reflection reaction. AllFacesAtOnce is the middle ground. IndividualFaces is the lightest but least responsive.",
					acceptableValues));

			ReflectionResolution = ShaderServant.Instance.Config.Bind("Reflections", "Resolution", 128,
				new ConfigDescription("The resolution of reflections. More means better but also more intensive.",
					new AcceptableValueList<int>(16, 32, 64, 128, 256, 512, 1024, 2048)));

			ReflectionRange = ShaderServant.Instance.Config.Bind("Reflections", "Range", 512f,
				"From how far away a reflecting object will reflect. This is the relationship between your camera and object's distance.");
		}
	}
}