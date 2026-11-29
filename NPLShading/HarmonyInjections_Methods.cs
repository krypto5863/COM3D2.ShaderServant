using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using HarmonyLib;
using UnityEngine;
using Object = UnityEngine.Object;

namespace ShaderServant
{
	public partial class HarmonyInjections
	{
		public static bool SwapMaterialShader(string shaderFileName, ref Material currentMaterial)
		{
			//Only read from, so the pack material itself is used rather than a copy.
			if (ShaderServant.TryFindLoadedMaterialByShaderName(shaderFileName, out var materialFile) == false)
			{
				return true;
			}

			currentMaterial.shader = materialFile.shader;
			currentMaterial.shaderKeywords = materialFile.shaderKeywords.Clone() as string[];
			currentMaterial.CopyPropertiesFromMaterial(materialFile);

#if DEBUG
			ShaderServant.PluginLogger.LogDebug($"Located un-found shader: {currentMaterial.name} | {currentMaterial.shader}");
#endif

			return false;
		}

		public static bool SwapMaterial(string shaderMaterialName, ref Material currentMaterial)
		{
			if (ShaderServant.TryGetMaterialFileByMaterialName(shaderMaterialName, out var externalMaterial) == false)
			{
				return true;
			}

			currentMaterial = externalMaterial;
			return false;
		}

		public static bool HandleExtraTextureTypes(string propertyName, string textureType, ref BinaryReader reader, ref Material material)
		{
#if DEBUG
			ShaderServant.PluginLogger.LogDebug($"Was called to work on: {propertyName} {textureType} Gonna see if this is a viable type we handle...");
#endif

			if (textureType.Equals("cube", StringComparison.OrdinalIgnoreCase) == false)
			{
				return false;
			}

			//Read the whole record up front so the stream stays aligned even if loading fails.
			var textureName = reader.ReadString();
			//Path. Discarding, currently useless.
			reader.ReadString();
			//Offset and scale. Discarding, meaningless for cubemaps.
			reader.ReadSingle();
			reader.ReadSingle();
			reader.ReadSingle();
			reader.ReadSingle();

			var cubemap = GetOrCreateCubemap(textureName);
			if (cubemap != null)
			{
				material.SetTexture(propertyName, cubemap);
			}

			return true;
		}

		private static readonly Dictionary<string, Cubemap> CubemapCache = new Dictionary<string, Cubemap>(StringComparer.OrdinalIgnoreCase);

		private static Cubemap GetOrCreateCubemap(string textureName)
		{
			//Unity's null check also catches cubemaps destroyed by an asset unload.
			if (CubemapCache.TryGetValue(textureName, out var cached) && cached != null)
			{
				return cached;
			}

#if DEBUG
			ShaderServant.PluginLogger.LogDebug($"Loading cube texture {textureName}");
#endif
			//A missing file makes the game assert (message box) before anything throws, so check first.
			if (TextureFileExists(textureName + ".tex") == false)
			{
				ShaderServant.PluginLogger.LogWarning($"Cube texture {textureName} could not be found.");
				return null;
			}

			Texture2D sourceTexture;
			try
			{
				sourceTexture = ImportCM.CreateTexture(textureName + ".tex");
			}
			catch (Exception e)
			{
				ShaderServant.PluginLogger.LogWarning($"Failed to load cube texture {textureName}: {e.Message}");
				return null;
			}

			if (sourceTexture == null)
			{
				ShaderServant.PluginLogger.LogWarning($"Cube texture {textureName} could not be found.");
				return null;
			}

			sourceTexture.name = textureName;

			try
			{
				return ConvertAndCacheCubemap(sourceTexture, textureName);
			}
			finally
			{
				//The source is a fresh copy from CreateTexture and is no longer needed once converted.
				Object.Destroy(sourceTexture);
			}
		}

		private static bool TextureFileExists(string fileName)
		{
			using (var file = GameUty.FileOpen(fileName, null))
			{
				return file != null && file.IsValid();
			}
		}

		//Cached cubemaps are only shared between loads; materials keep their own references, so this just lets unused ones be unloaded.
		internal static void ClearCubemapCache()
		{
			CubemapCache.Clear();
		}

		private static Cubemap ConvertAndCacheCubemap(Texture2D sourceTexture, string cacheKey)
		{
			Cubemap cubemap;
			try
			{
				cubemap = CubemapConverter.ByTexture2D(sourceTexture);
			}
			catch (Exception e)
			{
				//e.g. a texture that isn't CPU readable.
				ShaderServant.PluginLogger.LogWarning($"Failed to convert {cacheKey} to a cubemap: {e.Message}");
				return null;
			}

			if (cubemap == null)
			{
				return null;
			}

			cubemap.name = cacheKey;
			if (string.IsNullOrEmpty(cacheKey) == false)
			{
				CubemapCache[cacheKey] = cubemap;
			}

			return cubemap;
		}

		//Replaces Material.SetTexture for tex2d records. Like NPR, a 2D texture given to a "*cubetex*" property is
		//meant to be a cubemap, so it's converted instead of being set as a 2D texture the shader can't sample.
		public static void SetTextureOrCubemap(Material material, string propertyName, Texture texture)
		{
			if (texture is Texture2D texture2D && propertyName != null &&
			    propertyName.IndexOf("cubetex", StringComparison.OrdinalIgnoreCase) >= 0)
			{
				var cacheKey = texture2D.name;
				if (string.IsNullOrEmpty(cacheKey) || CubemapCache.TryGetValue(cacheKey, out var cubemap) == false || cubemap == null)
				{
					//The game still owns the 2D texture (it goes into the part's delete list), so it isn't destroyed here.
					cubemap = ConvertAndCacheCubemap(texture2D, cacheKey);
				}

				if (cubemap != null)
				{
					material.SetTexture(propertyName, cubemap);
					return;
				}
			}

			material.SetTexture(propertyName, texture);
		}

		public static bool DoExtraFloatPropertyTasks(string propertyName, float value, ref TBodySkin bodySkin, ref Material material)
		{
#if DEBUG
			ShaderServant.PluginLogger.LogDebug($"Now doing Float stuff... {propertyName} {value} {bodySkin?.m_strModelFileName} {material.name}");
#endif
			const string stencil1PropertyName = "_StencilID";
			const string stencil2PropertyName = "_StencilID2";
			var propertyIsStencil = propertyName.Equals(stencil1PropertyName) || propertyName.Equals(stencil2PropertyName);
			//Stencils need a maid; keywords don't, so materials loaded without a body part still get them.
			if (propertyIsStencil && bodySkin != null && NprShaderSupport.ConfigureStencilProperties(propertyName, bodySkin, material))
			{
				return false;
			}

			const string keywordSuffix = "_SSKEYWORD";
			var propertyIsKeyword = propertyName.EndsWith(keywordSuffix, StringComparison.OrdinalIgnoreCase);
			if (propertyIsKeyword)
			{
				SetKeywordProperty(propertyName, value, material, keywordSuffix);
				return false;
			}

			return true;
		}

		private static void SetKeywordProperty(string propertyName, float value, Material material, string keywordTag)
		{
			var targetPropName = propertyName.ToUpper().Replace(keywordTag, string.Empty);

#if DEBUG
				ShaderServant.PluginLogger.LogDebug($"Noticed Keyword {targetPropName}");
#endif

			// ReSharper disable once CompareOfFloatsByEqualityOperator
			if (value == 1f)
			{
				material.EnableKeyword(targetPropName);
			}
			else
			{
				material.DisableKeyword(targetPropName);
			}
		}

		public static Shader ResolveUnfoundShaderChange(Shader shader, string shaderName)
		{
			if (shader != null)
			{
				return shader;
			}

			return ShaderServant.TryFindLoadedMaterialByShaderName(shaderName, out var material) ? material.shader : null;
		}

		private static TextureWrapMode SetTextureWrapMode(string materialName)
		{
#if DEBUG
			ShaderServant.PluginLogger.LogDebug($"Checking WrapMode target for {materialName}");
#endif

			return materialName.StartsWith("gp03_", StringComparison.OrdinalIgnoreCase) ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
		}

		private static IEnumerator SkmDeepSearch(Material material)
		{
			yield return null;

			var watch = Stopwatch.StartNew();

			var attemptFrames = 0;
			while (++attemptFrames < 5)
			{
				var matchingSkinnedMeshRenderers = Object.FindObjectsOfType<SkinnedMeshRenderer>()
					.Where(r => r.sharedMaterials.Contains(material)).ToArray();

				if (!matchingSkinnedMeshRenderers.Any())
				{
					watch.Stop();
					yield return null;
					watch.Start();
					continue;
				}

				foreach (var skinnedMeshRenderer in matchingSkinnedMeshRenderers)
				{
					MeshUpdater.GetAndResetOrAddComponent(skinnedMeshRenderer);
				}

				break;
			}

#if DEBUG
			ShaderServant.PluginLogger.LogDebug($"Deep search complete! Attempts: {attemptFrames} | Success: {attemptFrames < 5} | Time: {watch.Elapsed}");
#endif
		}

		private static IEnumerator UpdaterCallBack(TBodySkin objectToAdd, Material material)
		{
			var attemptFrames = 0;
			while (attemptFrames < 5 && objectToAdd != null)
			{
				if (objectToAdd?.obj?.GetComponentInChildren<SkinnedMeshRenderer>(true) == null)
				{
					attemptFrames++;
					yield return null;
					continue;
				}

				AddMeshTracker(ref objectToAdd, ref material);
				yield break;
			}

			//PluginLogger.LogWarning("Couldn't find the SKM in the object... Resorting to a deep search...");
			yield return SkmDeepSearch(material);
		}

		[HarmonyPatch(typeof(ImportCM), nameof(ImportCM.ReadMaterial))]
		[HarmonyPostfix]
		public static void SetNprLightPoints(ref Material __result)
		{
			if (__result.HasProperty("_CUSTOMSPOTLIGHTDIR") == false &&
			    __result.HasProperty("_CUSTOMPOINTLIGHTDIR") == false)
			{
				return;
			}

			var enableLightDir = NprShaderSupport.IsInDanceScene ? 1.0f : 0.0f;

			__result.SetFloat("_CUSTOMSPOTLIGHTDIR", enableLightDir);
			__result.SetFloat("_CUSTOMPOINTLIGHTDIR", enableLightDir);
		}

		[HarmonyPatch(typeof(ImportCM), nameof(ImportCM.LoadMaterial))]
		[HarmonyPostfix]
		public static void AddMeshTracker(ref TBodySkin __1, ref Material __result)
		{
			if (__1 == null)
			{
				//The deep search is costly, so only do it for our own shaders.
				if (ShaderServant.IsShaderServantShader(__result.shader))
				{
					ShaderServant.Instance.StartCoroutine(SkmDeepSearch(__result));
				}

				return;
			}

			var renderer = __1.obj?.GetComponentInChildren<SkinnedMeshRenderer>(true);
			if (renderer == null)
			{
				ShaderServant.Instance.StartCoroutine(UpdaterCallBack(__1, __result));
				return;
			}

			MeshUpdater.GetAndResetOrAddComponent(renderer);
		}

		//Hackish fix for Kiss changing the shader in these particular items and in those exact slots for some reason...
		[HarmonyPatch(typeof(TBodySkin), nameof(TBodySkin.ChangeShader), typeof(int), typeof(Shader))]
		[HarmonyPrefix]
		public static bool FilterShaderChangeRequests(ref TBodySkin __instance, ref int __0)
		{
			//Only the body's slot 0 and the head's slot 5 are affected; leave every other request alone.
			if ((__instance.Category.Equals("body") == false || __0 != 0) &&
			    (__instance.Category.Equals("head") == false || __0 != 5))
			{
				return true;
			}

			var gameObject = __instance.obj;
			if (gameObject == null)
			{
				return false;
			}

			foreach (var transform in gameObject.transform.GetComponentsInChildren<Transform>(true))
			{
				var renderer = transform.GetComponent<Renderer>();
				if (renderer == null || __0 >= renderer.sharedMaterials.Length)
				{
					continue;
				}

				var currentMaterial = renderer.sharedMaterials[__0];

				if (currentMaterial != null && ShaderServant.IsShaderServantShader(currentMaterial.shader))
				{
#if DEBUG
						ShaderServant.PluginLogger.LogDebug($"Denied a shader change for {transform.gameObject.name}, our shaders may not be changed.");
#endif
					return false;
				}
			}

			return true;
		}
	}
}