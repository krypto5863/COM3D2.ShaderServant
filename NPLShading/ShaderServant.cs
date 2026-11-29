using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using CM3D2.Serialization;
using CM3D2.Serialization.Files;
using HarmonyLib;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection.Emit;
using System.Security;
using System.Security.Permissions;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Material = UnityEngine.Material;
using SecurityAction = System.Security.Permissions.SecurityAction;

//These two lines tell your plugin to not give a flying fuck about accessing private variables/classes whatever. It requires a publicized stub of the library with those private objects though.
[module: UnverifiableCode]
[assembly: SecurityPermission(SecurityAction.RequestMinimum, SkipVerification = true)]

namespace ShaderServant
{
	//This is the metadata set for your plugin.
	[BepInPlugin("ShaderServant", "ShaderServant", "1.3")]
	[BepInDependency("com.habeebweeb.com3d2.meidophotostudio", BepInDependency.DependencyFlags.SoftDependency)]
	[BepInDependency("org.bepinex.plugins.unityinjectorloader", BepInDependency.DependencyFlags.SoftDependency)]
	public class ShaderServant : BaseUnityPlugin
	{
		//static saving of the main instance. This makes it easier to run stuff like co-routines from static methods or accessing non-static vars.
		public static ShaderServant Instance { get; private set; }

		//Static var for the logger so you can log from other classes.
		internal static ManualLogSource PluginLogger => Instance.Logger;

		//Config entry variable. You set your configs to this.

		//Deep searching is so fast and so beneficial, it makes sense to make this standard behavior.
		//internal static ConfigEntry<bool> DeepSearchForSKMs;

		internal static ConfigEntry<int> ReflectionResolution;
		internal static ConfigEntry<float> ReflectionRange;
		internal static ConfigEntry<string> ReflectionTimeSlicingMode;

		internal static Material[] Materials;

		public static readonly string ShaderDirectory = Paths.GameRootPath + "\\ShaderServantPacks";
		public const string ShaderReportFile = "ShaderReport.txt";

		private void Awake()
		{
			//Useful for engaging co-routines or accessing variables non-static variables. Completely optional though.
			Instance = this;

			var plugs = Directory.GetFiles(Paths.PluginPath, "*", SearchOption.AllDirectories)
				.Select(t => Path.GetFileName(t).ToLower())
				.ToArray();

			var hasDependencies = plugs.Contains("cm3d2.serialization.dll");

			if (!hasDependencies)
			{
				PluginLogger.LogFatal("ShaderServant is missing some dependencies! Your game will now quit.");

				const string message = "ShaderServant is missing CM3D2.Serialization!\nShaderServant が CM3D2.Serialization がないよ!";
				Assert(message, "Missing Reference!");
				//NUty.WinMessageBox(NUty.GetWindowHandle(), message, "Missing Reference!", 0x00000010 | 0x00000000);
			}

			if (Directory.Exists(ShaderDirectory) == false)
			{
				PluginLogger.LogError("ShaderServant has nothing to load! ShaderServant will disable itself now...");
				return;
			}

			var shaderPackages = Directory.GetFiles(ShaderDirectory);

			IEnumerable<Material> materialList = new List<Material>();

			foreach (var shaderFile in shaderPackages)
			{
				if (Path.GetFileName(shaderFile).Equals(ShaderReportFile))
				{
					continue;
				}

				try
				{
					var shaderBundle = AssetBundle.LoadFromFile(shaderFile);
					materialList = materialList.Concat(shaderBundle.LoadAllAssets<Material>()).ToArray();
					shaderBundle.Unload(false);
				}
				catch
				{
					PluginLogger.LogError($"Failed to load {shaderFile}, are you sure this is an asset bundle?");
				}
			}

			Materials = materialList.ToArray();
			var shaderReport = new StringBuilder();

			foreach (var mat in Materials)
			{
				DontDestroyOnLoad(mat);
				PluginLogger.LogInfo($"\"{mat.shader.name}\" is declared by \"{mat.name}\"");
				shaderReport.AppendLine($"\nShader: {mat.shader.name}\nMaterial: {mat.name}\n");
			}

			File.WriteAllText(ShaderDirectory + "\\" + ShaderReportFile, shaderReport.ToString());

			var acceptableValues = new AcceptableValueList<string>(Enum.GetNames(typeof(ReflectionProbeTimeSlicingMode)));

			//Binds the configuration. In other words it sets your ConfigEntry var to your config setup.
			//DeepSearchForSKMs = Config.Bind("General", "Deep Search SkinnedMeshRenderers", false, "Not suggested, it can cause performance hikes when a third party plugin spawns an NPR item and it isn't directly supported by SS. However, it will make things work properly.");
			ReflectionTimeSlicingMode = Config.Bind("Reflections", "Time Slicing Mode", acceptableValues.AcceptableValues.FirstOrDefault(), new ConfigDescription("The refresh mode. This is how the reflections are rendered. NoTimeSlicing is worst performance, quickest reflection reaction. AllFacesAtOnce is the middle ground. IndividualFaces is the lightest but least responsive.", acceptableValues));
			ReflectionResolution = Config.Bind("Reflections", "Resolution", 128, new ConfigDescription("The resolution of reflections. More means better but also more intensive.", new AcceptableValueList<int>(16, 32, 64, 128, 256, 512, 1024, 2048)));
			ReflectionRange = Config.Bind("Reflections", "Range", 512f, "From how far away a reflecting object will reflect. This is the relationship between your camera and object's distance.");

			ReflectionResolution.SettingChanged += (s, e) =>
			{
				if (ReflectionProbeController._instance == null)
				{
					return;
				}

				ReflectionProbeController._instance.Probe.resolution = ReflectionResolution.Value;
			};

			ReflectionRange.SettingChanged += (s, e) =>
			{
				if (ReflectionProbeController._instance == null)
				{
					return;
				}

				ReflectionProbeController._instance.Probe.size = new Vector3(ReflectionRange.Value, ReflectionRange.Value, ReflectionRange.Value);
			};

			ReflectionTimeSlicingMode.SettingChanged += (s, e) =>
			{
				if (ReflectionProbeController._instance == null)
				{
					return;
				}

				ReflectionProbeController._instance.Probe.timeSlicingMode = (ReflectionProbeTimeSlicingMode)Enum.Parse(typeof(ReflectionProbeTimeSlicingMode), ReflectionTimeSlicingMode.Value); ;
			};
			

			SceneManager.sceneLoaded += NprShader.OnSceneLoaded;
			//Cached cubemaps are only shared between loads; materials keep their own references, so this just lets unused ones be unloaded.
			SceneManager.sceneLoaded += (scene, mode) => CubemapCache.Clear();

			//Installs the patches in the Main class.
			var harmony = Harmony.CreateAndPatchAll(typeof(ShaderServant));

			//Backported from the 2.5 branch. Patched on its own so a mismatch can't take the core patches down with it.
			try
			{
				harmony.PatchAll(typeof(ChangeShaderPatch));
			}
			catch (Exception e)
			{
				PluginLogger.LogWarning($"Couldn't patch TBodySkin.ChangeShader, shaders requested by name won't be resolved: {e.Message}");
			}

			/*
			try
			{
				harmony.PatchAll(typeof(MpsCompatibility));
			}
			catch
			{
				Debug.LogWarning("MPS was not patched! Might not be loaded...");
			}

			try
			{
				ComShCompatibility.PatchMethod(harmony);
			}
			catch
			{
				Debug.LogWarning("ComSH was not patched! Might not be loaded...");
			}
			*/

#if DEBUG
			PluginLogger.LogMessage("Boots are strapped!");
#endif
		}

		private static void Assert(string message, string title)
		{
			NUty.WinMessageBox(NUty.GetWindowHandle(), message, title, 0x00000010 | 0x00000000);
			Application.Quit();
		}

		public static bool LoadExternalMaterial(string shaderFileName, ref Material targetMaterial)
		{
			var materialFile = Materials.FirstOrDefault(r => r.shader.name.Equals(shaderFileName, StringComparison.OrdinalIgnoreCase));

			if (materialFile == null)
			{
				return true;
			}

			targetMaterial.shader = materialFile.shader;
			targetMaterial.shaderKeywords = materialFile.shaderKeywords.Clone() as string[];
			targetMaterial.CopyPropertiesFromMaterial(materialFile);

			//PluginLogger.LogInfo($"Located un-found shader: {targetMaterial.name} | {targetMaterial.shader}");

			return false;
		}

		public static bool LoadExternalMaterial2(string shaderMaterialName, ref Material material)
		{
			var someMaterial = Materials
				.FirstOrDefault(m => m.name.Equals(shaderMaterialName, StringComparison.OrdinalIgnoreCase));

			if (someMaterial == null)
			{
				return true;
			}

			material = someMaterial;
			return false;
		}

		public static void ForceNprCompatibility(ref BinaryReader reader, string file)
		{
			if (file.IndexOf("_NPRMAT_", 0, StringComparison.OrdinalIgnoreCase) < 0)
			{
				return;
			}

			if (!NprMaterialSwap(file, out var shaderName, out var shaderFile))
			{
				PluginLogger.LogError($"{file} has NPR keyword but a shader could not be resolved!");
				return;
			}

			var oldPosition = reader.BaseStream.Position;

			reader.BaseStream.Position = 0;

			var serializer = new CM3D2Serializer();
			Mate mate;
			try
			{
				mate = serializer.Deserialize<Mate>(reader.BaseStream);
			}
			catch (Exception e)
			{
				PluginLogger.LogError($"Couldn't read NPR material {file}, loading it unconverted: {e.Message}");
				reader.BaseStream.Position = oldPosition;
				return;
			}

			mate.material.shaderName = shaderName;
			mate.material.shaderFilename = shaderFile;

			foreach (var property in mate.material.properties)
			{
				//PluginLogger.LogInfo($"{property.name} {property.type}");

				if (property.type.Equals("f", StringComparison.OrdinalIgnoreCase) &&
					property.name.Contains("Toggle"))
				{
					property.name += "_ON_SSKEYWORD";
					//PluginLogger.LogInfo($"{property.type} renamed to {property.name}");
				}
			}

			var newStream = new MemoryStream();
			serializer.Serialize(newStream, mate);

			newStream.Position = oldPosition;
			reader = new BinaryReader(newStream);
		}

		private static bool NprMaterialSwap(string fileName, out string shaderName, out string shaderFile)
		{
			const string separator = "_NPRMAT_";
			var regex = new Regex(separator, RegexOptions.IgnoreCase);
			var shaderString = regex.Split(fileName).Last().Replace(".mate", string.Empty);

			shaderFile = "com3d2mod_" + shaderString;

			var materialFileName = shaderFile;
			var materialFile = Materials.FirstOrDefault(r => r.name.Equals(materialFileName, StringComparison.OrdinalIgnoreCase));

			if (materialFile == null)
			{
				shaderName = string.Empty;
				shaderFile = string.Empty;
				return false;
			}

			shaderName = materialFile.shader.name;
			return true;
		}

		public static bool HandleExtraTextureTypes(string propertyName, string textureType, ref BinaryReader reader, ref Material material)
		{
			//PluginLogger.LogInfo($"Was called to work on: {propertyName} {textureType} Gonna see if this is a viable type we handle...");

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

		private static bool TextureFileExists(string fileName)
		{
			using (var file = GameUty.FileOpen(fileName, null))
			{
				return file != null && file.IsValid();
			}
		}

		private static Cubemap GetOrCreateCubemap(string textureName)
		{
			//Unity's null check also catches cubemaps destroyed by an asset unload.
			Cubemap cached;
			if (CubemapCache.TryGetValue(textureName, out cached) && cached != null)
			{
				return cached;
			}

			//A missing file makes the game assert (message box) before anything throws, so check first.
			if (TextureFileExists(textureName + ".tex") == false)
			{
				PluginLogger.LogWarning($"Cube texture {textureName} could not be found.");
				return null;
			}

			Texture2D sourceTexture;
			try
			{
				sourceTexture = ImportCM.CreateTexture(textureName + ".tex");
			}
			catch (Exception e)
			{
				PluginLogger.LogWarning($"Failed to load cube texture {textureName}: {e.Message}");
				return null;
			}

			if (sourceTexture == null)
			{
				PluginLogger.LogWarning($"Cube texture {textureName} could not be found.");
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
				UnityEngine.Object.Destroy(sourceTexture);
			}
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
				PluginLogger.LogWarning($"Failed to convert {cacheKey} to a cubemap: {e.Message}");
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
			var texture2D = texture as Texture2D;
			if (texture2D != null && propertyName != null &&
				propertyName.IndexOf("cubetex", StringComparison.OrdinalIgnoreCase) >= 0)
			{
				var cacheKey = texture2D.name;
				Cubemap cubemap;
				if (string.IsNullOrEmpty(cacheKey) || CubemapCache.TryGetValue(cacheKey, out cubemap) == false || cubemap == null)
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

		//Routes the tex2d record's SetTexture through SetTextureOrCubemap, so "*cubetex*" properties get a cubemap.
		[HarmonyPatch(typeof(ImportCM), "ReadMaterial")]
		[HarmonyTranspiler]
		private static IEnumerable<CodeInstruction> InjectCubeTexPropertyConversion(IEnumerable<CodeInstruction> instructions)
		{
			var createTexture = AccessTools.Method(typeof(ImportCM), "CreateTexture", new[] { typeof(string) });
			var setTexture = AccessTools.Method(typeof(Material), "SetTexture", new[] { typeof(string), typeof(Texture) });

			var codeMatch = new CodeMatcher(instructions)
				.MatchForward(false, new CodeMatch(OpCodes.Call, createTexture))
				.MatchForward(false, new CodeMatch(OpCodes.Callvirt, setTexture));

			if (codeMatch.IsInvalid)
			{
				//Fail soft: another plugin may have replaced this call already. Only the cubetex conversion is lost.
				PluginLogger.LogWarning("Couldn't match ReadMaterial's tex2d SetTexture call! 2D textures on cubetex properties won't be converted.");
				return instructions;
			}

			//Same stack (material, name, texture), so the instance call can be swapped for the static one as-is.
			codeMatch.SetInstruction(new CodeInstruction(OpCodes.Call,
				AccessTools.Method(typeof(ShaderServant), nameof(SetTextureOrCubemap))).MoveLabelsFrom(codeMatch.Instruction));

			return codeMatch.InstructionEnumeration();
		}

		public static bool DoFloatStuff(string propertyName, float value, ref TBodySkin bodySkin, ref Material material)
		{
			//PluginLogger.LogInfo($"Now doing Float stuff... {propertyName} {value} {bodySkin.m_strModelFileName} {material.name}");

			if (bodySkin != null && (propertyName == "_StencilID" || propertyName == "_StencilID2") && (bodySkin.SlotId.ToString() == "head" || bodySkin.SlotId.ToString() == "hairF" || bodySkin.SlotId.ToString() == "hairS"))
			{
				var num5 = 0;
				if (propertyName == "_StencilID2")
				{
					num5 = 1;
				}

				//PluginLogger.LogInfo("Fetching GUID");

				var characterMgr = GameMain.Instance.CharacterMgr;
				var guid = bodySkin.body.maid.status.guid;

				//PluginLogger.LogInfo("Fetched GUID");

				if (!NprShader.SId.ContainsKey(guid) && NprShader.IsValid(bodySkin.body.maid) &&
					characterMgr.GetStockMaid(guid) && NprShader.SId.Count < 32)
				{
					for (var k = 0; k < characterMgr.GetStockMaidCount(); k++)
					{
						if (characterMgr.GetStockMaid(k) != null &&
							characterMgr.GetStockMaid(k).status.guid == guid)
						{
							NprShader.SId[guid] = 32 + NprShader.SId.Count * 2;
						}
					}
				}
				else if (!NprShader.SId.ContainsKey("def"))
				{
					NprShader.SId["def"] = 30 + NprShader.SId.Count * 2;
				}

				//PluginLogger.LogInfo("Did Stuff with GUID");

				if (NprShader.SId.ContainsKey(guid))
				{
					material.SetFloat(propertyName, NprShader.SId[guid] + num5);
				}
				else
				{
					material.SetFloat(propertyName, NprShader.SId["def"] + num5);
				}

				//PluginLogger.LogInfo("Done with Stencil GUID Stuff.");

				return false;
			}

			const string keywordTag = "_SSKEYWORD";

			if (propertyName.EndsWith(keywordTag, StringComparison.OrdinalIgnoreCase))
			{
				var targetPropName = propertyName.ToUpper().Replace(keywordTag, string.Empty);

				//PluginLogger.LogInfo($"Noticed Keyword {targetPropName}");

				// ReSharper disable once CompareOfFloatsByEqualityOperator
				if ((value == 1f))
				{
					material.EnableKeyword(targetPropName);
				}
				else
				{
					material.DisableKeyword(targetPropName);
				}

				return false;
			}

			return true;
		}

		private static IEnumerator SkmDeepSearch(Material material)
		{
			yield return null;

			var watch = Stopwatch.StartNew();

			//PluginLogger.LogWarning("Starting deep search for SkinnedMeshRenderer!");

			var attemptFrames = 0;
			while (++attemptFrames < 5)
			{
				//PluginLogger.LogWarning($"Deep search: #{attemptFrames}");

				var matchingSkinnedMeshRenderers = FindObjectsOfType<SkinnedMeshRenderer>()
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
					MeshUpdater.GetOrAddComponent(skinnedMeshRenderer);
				}

				break;
			}

#if DEBUG
			PluginLogger.LogDebug($"Deep search complete! Attempts: {attemptFrames} | Success: {attemptFrames < 5} | Time: {watch.Elapsed}");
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

		[HarmonyPatch(typeof(ImportCM), "LoadMaterial")]
		[HarmonyTranspiler]
		private static IEnumerable<CodeInstruction> LoadMaterialInjector(IEnumerable<CodeInstruction> instructions)
		{
			var codeMatch = new CodeMatcher(instructions);

			codeMatch = codeMatch.MatchForward(false,
					new CodeMatch(OpCodes.Ldloc_3),
					new CodeMatch(OpCodes.Ldarg_1),
					new CodeMatch(OpCodes.Ldarg_2),
					new CodeMatch(OpCodes.Call),
					new CodeMatch(OpCodes.Stloc_0)
				);

			//Don't fail silently: without this patch NPR materials quietly stop working.
			if (codeMatch.IsInvalid)
			{
				PluginLogger.LogError("Couldn't match LoadMaterial's ReadMaterial call! NPR materials won't be converted.");
				return instructions;
			}

			codeMatch = codeMatch
				.Insert(new CodeInstruction(OpCodes.Ldloca_S, 3),
					new CodeInstruction(OpCodes.Ldarg_0),
					new CodeInstruction(OpCodes.Call,
						typeof(ShaderServant).GetMethod(nameof(ForceNprCompatibility))));

			return codeMatch.InstructionEnumeration();
		}

		[HarmonyPatch(typeof(ImportCM), "ReadMaterial")]
		[HarmonyTranspiler]
		private static IEnumerable<CodeInstruction> LoadShaderMaterial2(IEnumerable<CodeInstruction> instructions,
			ILGenerator generator)
		{
			var codeMatch = new CodeMatcher(instructions);

			codeMatch = codeMatch.MatchForward(true,
				new CodeMatch(OpCodes.Ldloc_S),
				new CodeMatch(OpCodes.Ldnull),
				new CodeMatch(OpCodes.Call),
				new CodeMatch(OpCodes.Brfalse)
			);

			var newLabel = codeMatch.Instruction.operand;
			codeMatch = codeMatch.Advance(1);

			codeMatch = codeMatch
				.Insert(
					new CodeInstruction(OpCodes.Ldloc_2),
					new CodeInstruction(OpCodes.Ldloca_S, 4),
					new CodeInstruction(OpCodes.Call, typeof(ShaderServant).GetMethod(nameof(LoadExternalMaterial2))),
					new CodeInstruction(OpCodes.Brfalse_S, newLabel));

			return codeMatch.InstructionEnumeration();
		}

		[HarmonyPatch(typeof(ImportCM), "ReadMaterial")]
		[HarmonyTranspiler]
		private static IEnumerable<CodeInstruction> LoadShaderMaterial(IEnumerable<CodeInstruction> instructions, ILGenerator generator)
		{
			var codeMatch = new CodeMatcher(instructions);

			codeMatch = codeMatch.MatchForward(true,
				new CodeMatch(OpCodes.Ldstr),
				new CodeMatch(OpCodes.Ldloc_1),
				new CodeMatch(OpCodes.Call),
				new CodeMatch(OpCodes.Call),
				new CodeMatch(OpCodes.Br)
			);

			var newLabel = generator.DefineLabel();
			codeMatch.Labels.Add(newLabel);
			codeMatch.Advance(-4);

			codeMatch = codeMatch
				.Insert(
					new CodeInstruction(OpCodes.Ldloc_1),
					new CodeInstruction(OpCodes.Ldloca_S, 3),
					new CodeInstruction(OpCodes.Call, typeof(ShaderServant).GetMethod(nameof(LoadExternalMaterial))),
					new CodeInstruction(OpCodes.Brfalse_S, newLabel));

			return codeMatch.InstructionEnumeration();
		}

		[HarmonyPatch(typeof(ImportCM), "ReadMaterial")]
		[HarmonyTranspiler]
		private static IEnumerable<CodeInstruction> ExtraTextureTypes(IEnumerable<CodeInstruction> instructions, ILGenerator generator)
		{
			//Not fatal: a mismatch only loses cube texture records, so it mustn't take every other patch down with it.
			var original = instructions.ToList();
			try
			{
				return ExtraTextureTypesCore(original, generator).ToList();
			}
			catch (Exception e)
			{
				PluginLogger.LogWarning($"Couldn't patch ReadMaterial for cube textures, the cube texture type won't work: {e.Message}");
				return original;
			}
		}

		private static IEnumerable<CodeInstruction> ExtraTextureTypesCore(IEnumerable<CodeInstruction> instructions, ILGenerator generator)
		{
			var codeMatch = new CodeMatcher(instructions);

			//Find the block we want to inject
			codeMatch = codeMatch.MatchForward(false,
				new CodeMatch(OpCodes.Ldloc_S),
				new CodeMatch(OpCodes.Ldstr, "null"),
				new CodeMatch(OpCodes.Call),
				new CodeMatch(OpCodes.Brfalse)
			).ThrowIfNotMatch("Couldn't match texture type null if condition!");

			//Resolve the locals from the IL instead of hardcoding indices, which shift between game versions.
			var textureTypeLocal = GetLocalIndex(codeMatch.Instruction);
			var propertyNameLocal = FindPreviousReadStringLocal(codeMatch.Instructions(), codeMatch.Pos, textureTypeLocal);

			var newLabel = generator.DefineLabel();
			codeMatch.Labels.Add(newLabel);

			//Get the br destination
			var brMatch = codeMatch
				.MatchForward(false, new CodeMatch(OpCodes.Br)).Operand;

			//Go back and inject where we first started.
			codeMatch
				.Start()
				.MatchForward(false,
				new CodeMatch(OpCodes.Ldloc_S),
				new CodeMatch(OpCodes.Ldstr, "null"),
				new CodeMatch(OpCodes.Call),
				new CodeMatch(OpCodes.Brfalse)
			);

			//Add branch
			codeMatch = codeMatch
				.Insert(
					new CodeInstruction(OpCodes.Ldloc_S, propertyNameLocal),
					new CodeInstruction(OpCodes.Ldloc_S, textureTypeLocal),
					new CodeInstruction(OpCodes.Ldarga_S, 0),
					new CodeInstruction(OpCodes.Ldloca_S, 3),
					new CodeInstruction(OpCodes.Call,
						typeof(ShaderServant).GetMethod(nameof(HandleExtraTextureTypes))),
					new CodeInstruction(OpCodes.Brfalse_S, newLabel),
					new CodeInstruction(OpCodes.Br, brMatch));

			return codeMatch.InstructionEnumeration();
		}

		//In ReadMaterial the texture block reads the property name, then the texture type, each via BinaryReader.ReadString into a local.
		//Walks back from the texture type comparison and returns the local the property name was stored in.
		private static int FindPreviousReadStringLocal(List<CodeInstruction> instructions, int position, int textureTypeLocal)
		{
			var readString = AccessTools.Method(typeof(BinaryReader), nameof(BinaryReader.ReadString));
			var foundTextureTypeStore = false;

			for (var i = position - 1; i > 0; i--)
			{
				if (instructions[i].IsStloc() == false || instructions[i - 1].Calls(readString) == false)
				{
					continue;
				}

				var local = GetLocalIndex(instructions[i]);
				if (foundTextureTypeStore)
				{
					return local;
				}

				foundTextureTypeStore = local == textureTypeLocal;
			}

			throw new InvalidOperationException("Couldn't resolve the texture property name local in ReadMaterial!");
		}

		private static int GetLocalIndex(CodeInstruction instruction)
		{
			var opCode = instruction.opcode;
			if (opCode == OpCodes.Ldloc_0 || opCode == OpCodes.Stloc_0) return 0;
			if (opCode == OpCodes.Ldloc_1 || opCode == OpCodes.Stloc_1) return 1;
			if (opCode == OpCodes.Ldloc_2 || opCode == OpCodes.Stloc_2) return 2;
			if (opCode == OpCodes.Ldloc_3 || opCode == OpCodes.Stloc_3) return 3;

			var local = instruction.operand as System.Reflection.LocalVariableInfo;
			if (local != null)
			{
				return local.LocalIndex;
			}

			var index = instruction.operand as IConvertible;
			if (index != null)
			{
				return index.ToInt32(null);
			}

			throw new ArgumentException($"Instruction {instruction} does not reference a local.");
		}

		[HarmonyPatch(typeof(ImportCM), "ReadMaterial")]
		[HarmonyTranspiler]
		private static IEnumerable<CodeInstruction> InjectTextureWrapModeResolver(IEnumerable<CodeInstruction> instructions)
		{
			var codeMatch = new CodeMatcher(instructions);

			//ReadMaterial stores the material name from its first ReadString.
			var readString = AccessTools.Method(typeof(BinaryReader), nameof(BinaryReader.ReadString));
			var instructionList = codeMatch.Instructions();
			var materialNameIndex = instructionList.FindIndex(i => i.Calls(readString)) + 1;
			if (materialNameIndex <= 0 || instructionList[materialNameIndex].IsStloc() == false)
			{
				PluginLogger.LogWarning("Couldn't resolve the material name in ReadMaterial! gp03 wrap mode handling is off.");
				return instructions;
			}

			var materialNameLocal = GetLocalIndex(instructionList[materialNameIndex]);

			codeMatch = codeMatch.MatchForward(false,
				new CodeMatch(OpCodes.Ldloc_S),
				new CodeMatch(OpCodes.Ldc_I4_1),
				new CodeMatch(OpCodes.Callvirt,
					typeof(Texture).GetProperty(nameof(Texture.wrapMode))?.GetSetMethod())
			);

			if (codeMatch.IsInvalid)
			{
				if (IsWrapModeExtendLoaded())
				{
					PluginLogger.LogInfo("Skipping WrapMode patch as it seems WrapModeExtend has taken care of it...");
					return instructions;
				}

				//Not fatal: gp03 clamping is all that's lost.
				PluginLogger.LogWarning("Couldn't match the texture wrap mode setter in ReadMaterial! gp03 wrap mode handling is off.");
				return instructions;
			}

			//Replace the hardcoded Clamp with a per-material wrap mode.
			return codeMatch
				.Advance(1)
				.RemoveInstruction()
				.Insert(
					new CodeInstruction(OpCodes.Ldloc_S, materialNameLocal),
					new CodeInstruction(OpCodes.Call, typeof(ShaderServant).GetMethod(nameof(SetTextureWrapMode))))
				.InstructionEnumeration();
		}

		public static TextureWrapMode SetTextureWrapMode(string materialName)
		{
			//GP03 materials are authored for Clamp; everything else repeats.
			return materialName != null && materialName.StartsWith("gp03_", StringComparison.OrdinalIgnoreCase) ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
		}

		private static bool IsWrapModeExtendLoaded()
		{
			foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
			{
				Type[] types;
				try
				{
					types = assembly.GetTypes();
				}
				catch (System.Reflection.ReflectionTypeLoadException e)
				{
					types = e.Types.Where(t => t != null).ToArray();
				}

				if (types.Any(t => t.Name.Equals("WrapModeExtend")))
				{
					return true;
				}
			}

			return false;
		}

		public static Shader ResolveUnfoundShaderChange(Shader shader, string shaderName)
		{
			if (shader != null)
			{
				return shader;
			}

			var materialFile = Materials.FirstOrDefault(r => r.shader.name.Equals(shaderName, StringComparison.OrdinalIgnoreCase));
			return materialFile != null ? materialFile.shader : null;
		}

		[HarmonyPatch(typeof(ImportCM), "ReadMaterial")]
		[HarmonyTranspiler]
		private static IEnumerable<CodeInstruction> FloatValueExtensions(IEnumerable<CodeInstruction> instructions, ILGenerator generator)
		{
			var codeMatch = new CodeMatcher(instructions);

			codeMatch = codeMatch.MatchForward(true,
				new CodeMatch(OpCodes.Ldloc_3),
				new CodeMatch(OpCodes.Ldloc_S),
				new CodeMatch(OpCodes.Ldloc_S),
				new CodeMatch(OpCodes.Callvirt, typeof(Material).GetMethod("SetFloat", new[] { typeof(string), typeof(float) })),
				new CodeMatch(OpCodes.Br)
			);

			var newLabel = generator.DefineLabel();
			codeMatch.Labels.Add(newLabel);
			codeMatch.Advance(-4);

			codeMatch = codeMatch
				.Insert(
					new CodeInstruction(OpCodes.Ldloc_S, 10),
					new CodeInstruction(OpCodes.Ldloc_S, 21),
					new CodeInstruction(OpCodes.Ldarga_S, 1),
					new CodeInstruction(OpCodes.Ldloca_S, 3),
					new CodeInstruction(OpCodes.Call,
						typeof(ShaderServant).GetMethod(nameof(DoFloatStuff))),
					new CodeInstruction(OpCodes.Brfalse_S, newLabel));

			return codeMatch.InstructionEnumeration();
		}

		[HarmonyPatch(typeof(ImportCM), "ReadMaterial")]
		[HarmonyPostfix]
		public static void SetNprLightPoints(ref Material __result)
		{
			if (__result.HasProperty("_CUSTOMSPOTLIGHTDIR") == false && __result.HasProperty("_CUSTOMPOINTLIGHTDIR") == false)
			{
				return;
			}

			var enableLightDir = NprShader.IsDance ? 1.0f : 0.0f;

			__result.SetFloat("_CUSTOMSPOTLIGHTDIR", enableLightDir);
			__result.SetFloat("_CUSTOMPOINTLIGHTDIR", enableLightDir);
		}

		[HarmonyPatch(typeof(ImportCM), "LoadMaterial")]
		[HarmonyPostfix]
		public static void AddMeshTracker(ref TBodySkin __1, ref Material __result)
		{
			//PluginLogger.LogInfo($"Done loading material {__result.name} with {__result.shader.name} @\n{Environment.StackTrace}");

			if (__1 == null)
			{
				//PluginLogger.LogWarning("TBodySkin was passed as null! Resorting to a deep search...");
				//The deep search is costly, so only do it for our own shaders.
				var material = __result;
				if (material != null && Materials.Any(m => m.shader == material.shader))
				{
					Instance.StartCoroutine(SkmDeepSearch(material));
				}

				return;
			}

			var renderer = __1.obj?.GetComponentInChildren<SkinnedMeshRenderer>(true);
			if (renderer == null)
			{
				//PluginLogger.LogWarning("Could not find an SKM in the processed material!! Will attempt adding the updater next frame...");
				Instance.StartCoroutine(UpdaterCallBack(__1, __result));
				return;
			}

			MeshUpdater.GetOrAddComponent(renderer);
		}

		//Hackish fix for Kiss changing the shader in these particular items and in those exact slots for some reason...
		[HarmonyPatch(typeof(TBodySkin), "ChangeShader", typeof(int), typeof(Shader))]
		[HarmonyPrefix]
		public static bool FilterShaderChangeRequests(ref TBodySkin __instance, ref int __0, ref Shader __1)
		{
			if ((__instance.Category.Equals("body") == false || __0 != 0) && (__instance.Category.Equals("head") == false || __0 != 5))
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
				var component = transform.GetComponent<Renderer>();
				if (component == null || __0 >= component.sharedMaterials.Length)
				{
					continue;
				}

				var previousMaterial = component.sharedMaterials[__0];

				if (previousMaterial != null && previousMaterial.shader != null && Materials.Any(r => r.shader == previousMaterial.shader))
				{
					//PluginLogger.LogInfo("Denied a shader change, our shaders may not be changed.");
					return false;
				}
			}

			return true;
		}
	}

	internal static class ChangeShaderPatch
	{
		//When a shader requested by name isn't among the game's resources, fall back to ShaderServant's shaders.
		[HarmonyPatch(typeof(TBodySkin), "ChangeShader", typeof(int), typeof(string))]
		[HarmonyTranspiler]
		private static IEnumerable<CodeInstruction> InjectChangeShaderCustomResolutionIfShaderNotFound(IEnumerable<CodeInstruction> instructions)
		{
			var changeShaderByShader = AccessTools.Method(typeof(TBodySkin), "ChangeShader", new[] { typeof(int), typeof(Shader) });

			//Matches on the called methods themselves; CodeMatch's name argument only labels a match.
			var codeMatch = new CodeMatcher(instructions)
				.MatchForward(true,
					new CodeMatch(i => (i.opcode == OpCodes.Call || i.opcode == OpCodes.Callvirt) && IsResourcesLoad(i.operand)),
					new CodeMatch(i => (i.opcode == OpCodes.Call || i.opcode == OpCodes.Callvirt) && Equals(i.operand, changeShaderByShader)));

			//Return the original rather than throwing: a throwing transpiler stays registered and breaks later patches of this method.
			if (codeMatch.IsInvalid)
			{
				ShaderServant.PluginLogger.LogWarning("Couldn't match ChangeShader's Resources.Load call! Shaders requested by name won't be resolved.");
				return instructions;
			}

			return codeMatch
				.Insert(
					new CodeInstruction(OpCodes.Ldarg_2),
					new CodeInstruction(OpCodes.Call, typeof(ShaderServant).GetMethod(nameof(ShaderServant.ResolveUnfoundShaderChange))))
				.InstructionEnumeration();
		}

		private static bool IsResourcesLoad(object operand)
		{
			var method = operand as System.Reflection.MethodInfo;
			return method != null && method.DeclaringType == typeof(Resources) && method.Name == "Load";
		}
	}
}