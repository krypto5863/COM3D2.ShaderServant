using BepInEx;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;
using Object = UnityEngine.Object;

namespace ShaderServant
{
	internal static class FileMaterialService
	{
		internal static readonly string ShaderDirectory = Paths.GameRootPath + "\\ShaderServantPacks";
		internal const string ShadersLoadedTextFileName = "ShaderReport.txt";

		internal static Material[] Materials { get; private set; }

		internal static void LoadAndListShadersAndMaterials()
		{
			var shaderMaterialBundles = GetAllShaderMaterialBundles()
				.ToArray();
			if (shaderMaterialBundles.Length <= 0)
			{
				ShaderServant.PluginLogger.LogError("ShaderServant has nothing to load! ShaderServant will disable itself now...");
				return;
			}

			var materialList = LoadMaterialsFromBundles(shaderMaterialBundles)
				.ToArray();

			Materials = materialList;
			CreateShaderListTextFile();
		}

		private static IEnumerable<string> GetAllShaderMaterialBundles()
		{
			try
			{
				return Directory.EnumerateFiles(ShaderDirectory);
			}
			catch (DirectoryNotFoundException)
			{
				return Enumerable.Empty<string>();
			}
		}

		private static IEnumerable<Material> LoadMaterialsFromBundles(IEnumerable<string> shaderMaterialBundles)
		{
			var materials = new List<Material>();
			foreach (var shaderMaterialBundle in shaderMaterialBundles)
			{
				if (Path.GetFileName(shaderMaterialBundle).Equals(ShadersLoadedTextFileName))
				{
					continue;
				}

				var materialCollection = LoadBundleAndExtractMaterials(shaderMaterialBundle);
				materials.AddRange(materialCollection);
			}

			return materials;
		}

		private static Material[] LoadBundleAndExtractMaterials(string shaderMaterialBundle)
		{
			try
			{
				//Returns null rather than throwing for non-bundles or bundles that are already loaded.
				var bundle = AssetBundle.LoadFromFile(shaderMaterialBundle);
				if (bundle == null)
				{
					ShaderServant.PluginLogger.LogError($"Failed to load {shaderMaterialBundle}, are you sure this is an asset bundle that isn't already loaded?");
					return Array.Empty<Material>();
				}

				var materials = bundle.LoadAllAssets<Material>();
				bundle.Unload(false);
				return materials ?? Array.Empty<Material>();
			}
			catch (Exception e)
			{
				ShaderServant.PluginLogger.LogError($"Failed to load {shaderMaterialBundle}: {e.Message}");
				return Array.Empty<Material>();
			}
		}

		private static void CreateShaderListTextFile()
		{
			var shaderReport = new StringBuilder();

			foreach (var mat in Materials)
			{
				ShaderServant.PluginLogger.LogInfo($"\"{mat.shader.name}\" is declared by \"{mat.name}\"");
				shaderReport.AppendLine($"\nShader: {mat.shader.name}\nMaterial: {mat.name}\n");
			}

			var shaderReportOutputPath = Path.Combine(ShaderDirectory, ShadersLoadedTextFileName);
			File.WriteAllText(shaderReportOutputPath, shaderReport.ToString());
		}
	}
}