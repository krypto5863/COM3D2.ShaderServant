using BepInEx;
using BepInEx.Logging;
using Mono.Collections.Generic;
using System;
using System.Collections;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Security;
using System.Security.Permissions;
using HarmonyLib;
using UnityEngine;
using UnityEngine.SceneManagement;
using Material = UnityEngine.Material;
using SecurityAction = System.Security.Permissions.SecurityAction;

//These two lines tell your plugin to not give a flying fuck about accessing private variables/classes whatever. It requires a publicized stub of the library with those private objects though.
[module: UnverifiableCode]
[assembly: SecurityPermission(SecurityAction.RequestMinimum, SkipVerification = true)]

namespace ShaderServant
{
	[BepInPlugin(GUID, Name, Version)]
	public partial class ShaderServant : BaseUnityPlugin
	{
		public const string GUID = "org.krypto5863.com3d2.shaderservant";
		public const string Name = "ShaderServant";
		public const string Version = "1.5";

		public static ReadOnlyCollection<Material> Materials => new ReadOnlyCollection<Material>(LoadedMaterials
			.Select(m => new Material(m))
			.ToArray());

		//The pack materials themselves. Null until the first scene loads, or if no packs exist.
		private static Material[] LoadedMaterials => FileMaterialService.Materials ?? Array.Empty<Material>();

		internal static ShaderServant Instance { get; private set; }
		internal static ManualLogSource PluginLogger => Instance.Logger;

		private void Awake()
		{
			Instance = this;

			CheckDependencies();
			Settings.ConfigureSettings();

			SceneManager.sceneLoaded += OnSceneLoaded;
			SceneManager.sceneLoaded += NprShaderSupport.OnSceneLoaded;
			SceneManager.sceneLoaded += (scene, mode) => HarmonyInjections.ClearCubemapCache();

			Harmony.CreateAndPatchAll(typeof(HarmonyInjections));

#if DEBUG
			PluginLogger.LogMessage("Boots are strapped!");
#endif
		}

		private static void CheckDependencies()
		{
			var bepinexPlugins = Directory.EnumerateFiles(Paths.PluginPath, "*", SearchOption.AllDirectories)
				.Select(t => Path.GetFileName(t).ToLower())
				.ToArray();

			var hasDependencies = bepinexPlugins.Contains("cm3d2.serialization.dll");

			if (hasDependencies)
			{
				return;
			}

			PluginLogger.LogFatal("ShaderServant is missing some dependencies! Your game will now quit.");

			const string message = "ShaderServant is missing CM3D2.Serialization!\nShaderServant が CM3D2.Serialization がないよ!";
			ShowErrorMessageAndQuitGame(message, "Missing Reference!");
		}

		private static void ShowErrorMessageAndQuitGame(string message, string title)
		{
			NUty.WinMessageBox(NUty.GetWindowHandle(), message, title, 0x00000010 | 0x00000000);
			Application.Quit();
		}

		private void OnSceneLoaded(Scene arg0, LoadSceneMode arg1)
		{
			FileMaterialService.LoadAndListShadersAndMaterials();
			SceneManager.sceneLoaded -= OnSceneLoaded;
		}

		public static bool TryGetMaterialFileByShaderName(string shaderFileName, out Material materialFile)
		{
			materialFile = CopyFirstLoadedMaterial(r => r.shader.name.Equals(shaderFileName, StringComparison.OrdinalIgnoreCase));
			return materialFile != null;
		}

		public static bool TryGetMaterialFileByMaterialName(string materialFileName, out Material materialFile)
		{
			materialFile = CopyFirstLoadedMaterial(r => r.name.Equals(materialFileName, StringComparison.OrdinalIgnoreCase));
			return materialFile != null;
		}

		//Only copies the match, rather than copying every pack material on each lookup.
		private static Material CopyFirstLoadedMaterial(Func<Material, bool> predicate)
		{
			var source = LoadedMaterials.FirstOrDefault(predicate);
			return source == null ? null : new Material(source);
		}

		//Returns the pack material itself, for callers that only read from it. Must not be modified.
		internal static bool TryFindLoadedMaterialByShaderName(string shaderName, out Material material)
		{
			material = LoadedMaterials.FirstOrDefault(r => r.shader.name.Equals(shaderName, StringComparison.OrdinalIgnoreCase));
			return material != null;
		}

		internal static bool TryFindLoadedMaterialByMaterialName(string materialName, out Material material)
		{
			material = LoadedMaterials.FirstOrDefault(r => r.name.Equals(materialName, StringComparison.OrdinalIgnoreCase));
			return material != null;
		}

		internal static bool IsShaderServantShader(Shader shader)
		{
			return shader != null && LoadedMaterials.Any(m => m.shader == shader);
		}
	}
}