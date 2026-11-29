using CM3D2.Serialization.Types;
using HarmonyLib;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using UnityEngine;
using Debug = UnityEngine.Debug;
using Material = UnityEngine.Material;

namespace ShaderServant
{
	public partial class HarmonyInjections
	{
		[HarmonyPatch(typeof(ImportCM), nameof(ImportCM.LoadMaterial))]
		[HarmonyTranspiler]
		public static IEnumerable<CodeInstruction> InjectNprMaterialConversionBeforeReadMaterial(IEnumerable<CodeInstruction> instructions)
		{
			var codeMatch = new CodeMatcher(instructions);

			var readMaterialCallAndArguments = new[]
			{
				new CodeMatch(OpCodes.Dup),
				new CodeMatch(OpCodes.Ldarg_1),
				new CodeMatch(OpCodes.Ldarg_2),
				new CodeMatch(OpCodes.Ldloc_2),
				new CodeMatch(OpCodes.Call)
			};

			var loadFileNameArgAndCallNprConversion = new[]
			{
				new CodeInstruction(OpCodes.Ldarg_0),
				new CodeInstruction(OpCodes.Call,
					typeof(NprConverter).GetMethod(nameof(NprConverter.RewriteNprFileToNormalMateFile)))
			};

			//Code should be injected directly after the BinaryReader is on the stack, but before ReadMaterial and it's other arguments are loaded.
			//The called function should return a binary reader to continue the operation.
			codeMatch = codeMatch.MatchForward(false, readMaterialCallAndArguments)
				.ThrowIfNotMatch("Couldn't match LoadMaterial's ReadMaterial function call block!")
				.Insert(loadFileNameArgAndCallNprConversion);

			return codeMatch.InstructionEnumeration();
		}

		[HarmonyPatch(typeof(ImportCM), nameof(ImportCM.ReadMaterial))]
		[HarmonyTranspiler]
		public static IEnumerable<CodeInstruction> InjectResolveUnfoundShaderMaterial(IEnumerable<CodeInstruction> instructions,
			ILGenerator generator)
		{
			var codeMatch = new CodeMatcher(instructions);

			var ifMaterialIsNull = new[]
			{
				new CodeMatch(OpCodes.Ldloc_S),
				new CodeMatch(OpCodes.Ldnull),
				new CodeMatch(OpCodes.Call),
				new CodeMatch(OpCodes.Brfalse),
				new CodeMatch(OpCodes.Ldstr, "DefMaterialが見つかりません。")
			};

			codeMatch = codeMatch.MatchForward(true, ifMaterialIsNull)
				.ThrowIfNotMatch("Couldn't match ReadMaterial's branching!");

			codeMatch.Advance(-1);
			//Get Brfalse jump position
			var beforeNDebugAssert = codeMatch.Instruction.operand;
			codeMatch.Advance(1);

			var ifSwapMaterialSucceeds = new[]
			{
				new CodeInstruction(OpCodes.Ldloc_2),
				new CodeInstruction(OpCodes.Ldloca_S, 8),
				new CodeInstruction(OpCodes.Call,
					typeof(HarmonyInjections).GetMethod(nameof(SwapMaterial))),
				new CodeInstruction(OpCodes.Brfalse_S, beforeNDebugAssert)
			};

			//Should inject a small if branch that will bypass debug assertion and replace the entire material.
			codeMatch = codeMatch
				.Insert(ifSwapMaterialSucceeds);

			return codeMatch.InstructionEnumeration();
		}

		[HarmonyPatch(typeof(ImportCM), nameof(ImportCM.ReadMaterial))]
		[HarmonyTranspiler]
		public static IEnumerable<CodeInstruction> InjectResolveUnfoundShader(IEnumerable<CodeInstruction> instructions,
			ILGenerator generator)
		{
			var codeMatch = new CodeMatcher(instructions);

			var debugLogWarningOnSecondBranch = new[]
			{
				new CodeMatch(OpCodes.Ldstr, "not found shader in change. -> "),
				new CodeMatch(OpCodes.Ldloc_1),
				new CodeMatch(OpCodes.Call),
				new CodeMatch(OpCodes.Call, typeof(Debug).GetMethod(nameof(Debug.LogWarning), new []{typeof(object)})),
				new CodeMatch(OpCodes.Br)
			};

			codeMatch = codeMatch.MatchForward(true, debugLogWarningOnSecondBranch)
				.ThrowIfNotMatch("Couldn't match ReadMaterial's Debug.LogWarning for non-gp03!");

			var afterLogWarningBeforeNextBranch = generator.DefineLabel();
			codeMatch.Labels.Add(afterLogWarningBeforeNextBranch);

			//Go back before the warning call is constructed.
			codeMatch.Advance(-4);

			var ifShaderServantResolvesMaterial = new[]
			{
				new CodeInstruction(OpCodes.Ldloc_1),
				new CodeInstruction(OpCodes.Ldloca_S, 3),
				new CodeInstruction(OpCodes.Call,
					typeof(HarmonyInjections).GetMethod(nameof(SwapMaterialShader))),
				new CodeInstruction(OpCodes.Brfalse_S, afterLogWarningBeforeNextBranch)
			};

			//Should inject a method call to swap the material shader if found right before the shader not found error.
			codeMatch = codeMatch
				.Insert(ifShaderServantResolvesMaterial);

			return codeMatch.InstructionEnumeration();
		}

		[HarmonyPatch(typeof(ImportCM), nameof(ImportCM.ReadMaterial))]
		[HarmonyTranspiler]
		public static IEnumerable<CodeInstruction> InjectCubeTextureTypeProcessing(IEnumerable<CodeInstruction> instructions,
			ILGenerator generator)
		{
			var codeMatch = new CodeMatcher(instructions);

			var ifTextureTypeStringSaysNull = new[]
			{
				new CodeMatch(OpCodes.Ldloc_S),
				new CodeMatch(OpCodes.Ldstr, "null"),
				new CodeMatch(OpCodes.Call),
				new CodeMatch(OpCodes.Brfalse)
			};

			codeMatch = codeMatch
				.MatchForward(false, ifTextureTypeStringSaysNull)
				.ThrowIfNotMatch("Couldn't match texture type null if condition!");

			//Resolve the locals from the IL instead of hardcoding indices, which shift between game versions.
			var textureTypeLocal = GetLocalIndex(codeMatch.Instruction);
			var propertyNameLocal = FindPreviousReadStringLocal(codeMatch.Instructions(), codeMatch.Pos, textureTypeLocal);

			var beforeIfNullStringComparison = generator.DefineLabel();
			codeMatch.Labels.Add(beforeIfNullStringComparison);

			var branchReturnPoint = codeMatch
				.MatchForward(false, new CodeMatch(OpCodes.Br))
				.Operand;

			codeMatch
				.Start()
				.MatchForward(false, ifTextureTypeStringSaysNull);

			var ifTextureTypeWasHandledContinue = new[]
			{
				new CodeInstruction(OpCodes.Ldloc_S, propertyNameLocal),
				new CodeInstruction(OpCodes.Ldloc_S, textureTypeLocal),
				new CodeInstruction(OpCodes.Ldarga_S, 0),
				new CodeInstruction(OpCodes.Ldloca_S, 3),
				new CodeInstruction(OpCodes.Call,
					typeof(HarmonyInjections).GetMethod(nameof(HandleExtraTextureTypes))),
				new CodeInstruction(OpCodes.Brfalse_S, beforeIfNullStringComparison),
				new CodeInstruction(OpCodes.Br, branchReturnPoint)
			};

			codeMatch = codeMatch
				.Insert(ifTextureTypeWasHandledContinue);

			return codeMatch.InstructionEnumeration();
		}

		//In ReadMaterial the texture block reads the property name, then the texture type, each via BinaryReader.ReadString into a local.
		//Walks back from the texture type comparison and returns the local the property name was stored in.
		private static int FindPreviousReadStringLocal(List<CodeInstruction> instructions, int position, int textureTypeLocal)
		{
			var readString = AccessTools.Method(typeof(System.IO.BinaryReader), nameof(System.IO.BinaryReader.ReadString));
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

			switch (instruction.operand)
			{
				case System.Reflection.LocalVariableInfo local:
					return local.LocalIndex;
				case IConvertible index:
					return index.ToInt32(null);
				default:
					throw new ArgumentException($"Instruction {instruction} does not reference a local.");
			}
		}

		//Routes the tex2d record's SetTexture through SetTextureOrCubemap, so "*cubetex*" properties get a cubemap.
		[HarmonyPatch(typeof(ImportCM), nameof(ImportCM.ReadMaterial))]
		[HarmonyTranspiler]
		public static IEnumerable<CodeInstruction> InjectCubeTexPropertyConversion(IEnumerable<CodeInstruction> instructions)
		{
			var createTexture = AccessTools.Method(typeof(ImportCM), nameof(ImportCM.CreateTexture), new[] { typeof(string) });
			var setTexture = AccessTools.Method(typeof(Material), nameof(Material.SetTexture), new[] { typeof(string), typeof(Texture) });

			var codeMatch = new CodeMatcher(instructions)
				.MatchForward(false, new CodeMatch(OpCodes.Call, createTexture))
				.MatchForward(false, new CodeMatch(OpCodes.Callvirt, setTexture));

			if (codeMatch.IsInvalid)
			{
				//Fail soft: another plugin may have replaced this call already. Only the cubetex conversion is lost.
				ShaderServant.PluginLogger.LogWarning("Couldn't match ReadMaterial's tex2d SetTexture call! 2D textures on cubetex properties won't be converted.");
				return instructions;
			}

			//Same stack (material, name, texture), so the instance call can be swapped for the static one as-is.
			codeMatch.SetInstruction(new CodeInstruction(OpCodes.Call,
				AccessTools.Method(typeof(HarmonyInjections), nameof(SetTextureOrCubemap))).MoveLabelsFrom(codeMatch.Instruction));

			return codeMatch.InstructionEnumeration();
		}

		[HarmonyPatch(typeof(ImportCM), nameof(ImportCM.ReadMaterial))]
		[HarmonyTranspiler]
		public static IEnumerable<CodeInstruction> InjectTextureWrapModeResolver(
			IEnumerable<CodeInstruction> instructions)
		{
			var setTextureWrapModeClamp = new[]
			{
				new CodeMatch(OpCodes.Ldloc_S),
				new CodeMatch(OpCodes.Ldc_I4_1),
				new CodeMatch(OpCodes.Callvirt,
					typeof(Texture).GetProperty(nameof(Texture.wrapMode))?.GetSetMethod())
			};

			var codeMatch = new CodeMatcher(instructions)
				.MatchForward(false, setTextureWrapModeClamp);

			//Not fatal: WrapModeExtend patches the same call, and gp03 clamping is all that's lost otherwise.
			if (codeMatch.IsInvalid)
			{
				ShaderServant.PluginLogger.LogInfo("Couldn't match ReadMaterial's wrap mode call, likely WrapModeExtend is handling it. gp03 wrap mode handling is off.");
				return instructions;
			}

			var loadMaterialNameAndSetTextureWrapMode = new[]
			{
					new CodeInstruction(OpCodes.Ldloc_0),
					CodeInstruction.Call(typeof(HarmonyInjections), nameof(SetTextureWrapMode))
				};

			return codeMatch.Advance(1)
				.RemoveInstruction()
				.Insert(loadMaterialNameAndSetTextureWrapMode)
				.InstructionEnumeration();
		}

		[HarmonyPatch(typeof(ImportCM), nameof(ImportCM.ReadMaterial))]
		[HarmonyTranspiler]
		public static IEnumerable<CodeInstruction> InjectFloatValueExtensions(IEnumerable<CodeInstruction> instructions,
			ILGenerator generator)
		{
			var codeMatch = new CodeMatcher(instructions);

			var materialSetFloat = new[]
			{
				new CodeMatch(OpCodes.Ldloc_3),
				new CodeMatch(OpCodes.Ldloc_S),
				new CodeMatch(OpCodes.Ldloc_S),
				new CodeMatch(OpCodes.Callvirt,
					typeof(Material).GetMethod(nameof(Material.SetFloat),
						new[] { typeof(string), typeof(float) })),
				new CodeMatch(OpCodes.Br)
			};

			codeMatch = codeMatch.MatchForward(true, materialSetFloat)
				.ThrowIfNotMatch("Couldn't match Material.SetFloat call!");

			var beforeSetFloatCall = generator.DefineLabel();
			codeMatch.Labels.Add(beforeSetFloatCall);
			codeMatch.Advance(-4);

			var continueIfFloatWasHandled = new[]
			{
				new CodeInstruction(OpCodes.Ldloc_S, 12),
				new CodeInstruction(OpCodes.Ldloc_S, 20),
				new CodeInstruction(OpCodes.Ldarga_S, 1),
				new CodeInstruction(OpCodes.Ldloca_S, 3),
				new CodeInstruction(OpCodes.Call,
					typeof(HarmonyInjections).GetMethod(nameof(DoExtraFloatPropertyTasks))),
				new CodeInstruction(OpCodes.Brfalse_S, beforeSetFloatCall)
			};

			codeMatch = codeMatch
				.Insert(continueIfFloatWasHandled);

			return codeMatch.InstructionEnumeration();
		}

		[HarmonyPatch(typeof(TBodySkin), nameof(TBodySkin.ChangeShader), typeof(int), typeof(string))]
		[HarmonyTranspiler]
		public static IEnumerable<CodeInstruction> InjectChangeShaderCustomResolutionIfShaderNotFound(IEnumerable<CodeInstruction> instructions,
			ILGenerator generator)
		{
			var changeShaderByShader = AccessTools.Method(typeof(TBodySkin), nameof(TBodySkin.ChangeShader), new[] { typeof(int), typeof(Shader) });

			//Matches on the called methods themselves; CodeMatch's name argument only labels a match.
			var resourcesLoadChangeShaderCall = new[]
			{
				new CodeMatch(i => (i.opcode == OpCodes.Call || i.opcode == OpCodes.Callvirt) &&
				                   i.operand is MethodInfo method && method.DeclaringType == typeof(Resources) && method.Name == nameof(Resources.Load)),
				new CodeMatch(i => (i.opcode == OpCodes.Call || i.opcode == OpCodes.Callvirt) && Equals(i.operand, changeShaderByShader))
			};

			var codeMatch = new CodeMatcher(instructions).MatchForward(true, resourcesLoadChangeShaderCall);
			if (codeMatch.IsInvalid)
			{
				ShaderServant.PluginLogger.LogWarning("Couldn't match ChangeShader's Resources.Load call! Shader changes by name won't find pack shaders.");
				return instructions;
			}

			var resourcesLoadReturnIntercept = new[]
			{
					new CodeInstruction(OpCodes.Ldarg_2),
					CodeInstruction.Call(typeof(HarmonyInjections), nameof(ResolveUnfoundShaderChange))
				};

			codeMatch = codeMatch.Insert(resourcesLoadReturnIntercept);

			return codeMatch.InstructionEnumeration();
		}
	}
}