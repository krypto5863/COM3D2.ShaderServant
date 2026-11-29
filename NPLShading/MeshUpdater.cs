using System;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;

namespace ShaderServant
{
	internal class MeshUpdater : MonoBehaviour
	{
		public static MeshUpdater GetAndResetOrAddComponent(SkinnedMeshRenderer renderer)
		{
			var updater = renderer.GetComponent<MeshUpdater>();

			if (updater == null)
			{
				return renderer.gameObject.AddComponent<MeshUpdater>();
			}

			updater.Reset();
			return updater;
		}

		private bool InitialConfigurationCompleted { get; set; }
		private SkinnedMeshRenderer _renderer;

		private void Awake()
		{
			Reset();
		}

		private void Reset()
		{
			_renderer = gameObject.GetComponent<SkinnedMeshRenderer>();
			InitialConfigurationCompleted = false;
		}

		private void LateUpdate()
		{
			if (InitialConfigurationCompleted == false)
				PostUpdateMesh();
		}

		private void PostUpdateMesh()
		{
			InitialConfigurationCompleted = true;

			if (_renderer == null)
			{
				return;
			}

			RecalculateTangentsIfMissing(_renderer.sharedMesh);

			if (DoesAnyShaderUseReflections())
			{
				_renderer.reflectionProbeUsage = ReflectionProbeUsage.Simple;
				ReflectionProbeStarterTriggerStopper.Wake_Static();
			}
			else
			{
				_renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
			}
		}

		//Models that ship their own tangents (or that Kiss already calculated them for) must keep them untouched.
		private void RecalculateTangentsIfMissing(Mesh mesh)
		{
			if (mesh == null || mesh.HasVertexAttribute(VertexAttribute.Tangent))
			{
				return;
			}

#if DEBUG
			ShaderServant.PluginLogger.LogInfo($"Recalcing tangents on {gameObject.name}!");
#endif
			mesh.RecalculateTangents();
		}

		private bool DoesAnyShaderUseReflections()
		{
			return _renderer
				.sharedMaterials
				.Where(material => material != null && material.shader != null)
				.Select(material => material.shader.name)
				.Any(shaderName => shaderName.Contains("Reflection_", StringComparison.OrdinalIgnoreCase));
		}
	}
}