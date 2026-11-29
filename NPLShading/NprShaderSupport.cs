using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace ShaderServant
{
	//Code from NPR shader is here. Mostly heavily modified and optimized.
	internal static class NprShaderSupport
	{
		public static bool IsInDanceScene { get; private set; }

		private const string DefaultStencilID = "def";
		private const int StencilIDDefaultStartIndex = 30;
		private const int StencilIDsLimitAndStartIndex = 32;
		private const int StencilIDMultiplier = 2;
		private static readonly Dictionary<string, StencilIDs> MaidGuidsAndStencilIDs = new Dictionary<string, StencilIDs>();

		static NprShaderSupport()
		{
			CreateStencilIDDictionary();
		}

		private static void CreateStencilIDDictionary()
		{
			var defaultStencilId = StencilIDDefaultStartIndex + MaidGuidsAndStencilIDs.Count * StencilIDMultiplier;
			MaidGuidsAndStencilIDs.Add(DefaultStencilID, new StencilIDs(defaultStencilId));
		}

		internal static bool IsMaidLoadedAndVisible(Maid maid)
		{
			return maid != null && maid.body0 != null && maid.Visible;
		}

		internal static void OnSceneLoaded(Scene scene, LoadSceneMode loadSceneMode)
		{
			IsInDanceScene = scene.name.Contains("SceneDance_");

			//Stencil IDs are handed out per scene, so the limit isn't used up over a long session.
			MaidGuidsAndStencilIDs.Clear();
			CreateStencilIDDictionary();
			RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
			RenderSettings.reflectionBounces = 1;
		}

		//Returns false when the slot isn't one we manage, so the game sets the stencil value from the file as usual.
		internal static bool ConfigureStencilProperties(string propertyName, TBodySkin bodySkin, Material material)
		{
			var slotId = bodySkin.SlotId.ToString();
			var slotIsHeadOrHairs = slotId == "head" || slotId == "hairF" ||
									slotId == "hairS";

			if (slotIsHeadOrHairs == false)
			{
				return false;
			}

			var maid = bodySkin.body.maid;

			var stencilId = GetOrCreateStencilID(maid);
			var selectedStencilId = propertyName.Equals("_StencilID2") ? stencilId.StencilID2 : stencilId.StencilID1;
			SetStencilPropertyValues(propertyName, material, selectedStencilId);
			return true;
		}

		private static StencilIDs GetOrCreateStencilID(Maid maid)
		{
			var maidGuid = maid.status.guid;

			if (MaidGuidsAndStencilIDs.TryGetValue(maidGuid, out var stencilId))
			{
				return stencilId;
			}

			var characterMgr = GameMain.Instance.CharacterMgr;
			var isStockMaid = characterMgr.GetStockMaid(maidGuid) != null;
			var stencilIDLimitReached = MaidGuidsAndStencilIDs.Count >= StencilIDsLimitAndStartIndex;
			if (IsMaidLoadedAndVisible(maid) == false || isStockMaid == false || stencilIDLimitReached)
			{
				return MaidGuidsAndStencilIDs[DefaultStencilID];
			}

			var newMaidStencilId = StencilIDsLimitAndStartIndex + MaidGuidsAndStencilIDs.Count * StencilIDMultiplier;
			var stencilIds = new StencilIDs(newMaidStencilId);
			MaidGuidsAndStencilIDs[maidGuid] = stencilIds;
			return stencilIds;
		}

		private static void SetStencilPropertyValues(string propertyName, Material material, int stencilId)
		{
			material.SetFloat(propertyName, stencilId);
		}

		private readonly struct StencilIDs
		{
			public readonly int StencilID1;
			public readonly int StencilID2;

			public StencilIDs(int stencilID1)
			{
				StencilID1 = stencilID1;
				StencilID2 = stencilID1 + 1;
			}
		}
	}
}