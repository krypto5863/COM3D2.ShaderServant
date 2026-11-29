using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace ShaderServant
{
	public class ReflectionProbeStarterTriggerStopper : MonoSingleton<ReflectionProbeStarterTriggerStopper>
	{
		public ReflectionProbe Probe { get; private set; }
		private int _renderId = -1;

		private new void Awake()
		{
			base.Awake();
#if DEBUG
			ShaderServant.PluginLogger.LogInfo("Probe is waking up to ash and dust...");
#endif
			AddAndConfigureProbe();
			SleepProbe();
#if DEBUG
			ShaderServant.PluginLogger.LogInfo("Probe away!");
#endif
		}

		private void AddAndConfigureProbe()
		{
			Probe = gameObject.AddComponent<ReflectionProbe>();

			Probe.mode = ReflectionProbeMode.Realtime;
			Probe.resolution = Settings.ReflectionResolution.Value;
			Probe.size = new Vector3(Settings.ReflectionRange.Value, Settings.ReflectionRange.Value, Settings.ReflectionRange.Value);
			Probe.backgroundColor = new Color32(0, 0, 0, 0);
			Probe.clearFlags = ReflectionProbeClearFlags.SolidColor;
			Probe.refreshMode = ReflectionProbeRefreshMode.EveryFrame;
			Probe.timeSlicingMode = (ReflectionProbeTimeSlicingMode)Enum.Parse(typeof(ReflectionProbeTimeSlicingMode), Settings.ReflectionTimeSlicingMode.Value);
			Probe.boxProjection = true;
			Probe.hdr = true;
			Probe.cullingMask = -1;
			Probe.transform.position = new Vector3(0f, 0f, 0f);
		}

		public void Update()
		{
			var isProbeRendering = _renderId != -1 && Probe.IsFinishedRendering(_renderId) == false;
			if (isProbeRendering)
			{
#if DEBUG
				ShaderServant.PluginLogger.LogInfo("Probe is rendering. Please hold...");
#endif
				return;
			}

			MoveProbeToCameraPosition();

#if DEBUG
			ShaderServant.PluginLogger.LogInfo("Probe completed a render, will now re-render!");
#endif

			_renderId = Probe.RenderProbe();
		}

		private void MoveProbeToCameraPosition()
		{
			Probe.transform.rotation = Quaternion.identity;

			if (GameMain.Instance.VRDummyMode)
			{
				Probe.transform.position = GameMain.Instance.OvrMgr.OvrCamera.GetRealHeadTransform().position;
				Probe.center = GameMain.Instance.OvrMgr.OvrCamera.GetRealHeadTransform().position;
			}
			else if (NprShaderSupport.IsInDanceScene)
			{
				Probe.transform.position = new Vector3(GameMain.Instance.MainCamera.GetPos().x, 0.95894f, GameMain.Instance.MainCamera.GetPos().z);
				Probe.center = new Vector3(GameMain.Instance.MainCamera.GetPos().x, 0.95894f, GameMain.Instance.MainCamera.GetPos().z);
			}
			else
			{
				Probe.transform.position = GameMain.Instance.MainCamera.GetPos();
				Probe.center = GameMain.Instance.MainCamera.GetPos();
			}
		}

		private void WakeProbe()
		{
			if (isActiveAndEnabled)
			{
				return;
			}

			gameObject.SetActive(true);
		}

		public static void Wake_Static()
		{
			instance.WakeProbe();
		}

		private void SleepProbe()
		{
			gameObject.SetActive(false);
		}

		public static void Sleep_Static()
		{
			instance.SleepProbe();
		}
	}
}