using HarmonyLib;
using AmongUs.GameOptions;
using System.Linq;
using UnityEngine;
using System.Collections.Generic;
using System;
using Hazel;
using InnerNet;

namespace EvenMoreGameModes
{


[HarmonyPatch(typeof(GameStartManager), nameof(GameStartManager.Start))]
public static class GameStartManagerPatch
{
    private static PassiveButton cancelButton;

    public static void Postfix(GameStartManager __instance)
    {
        MapIconByName dleksMap = new()
        {
            Name = MapNames.Dleks,
            MapIcon = __instance.AllMapIcons[0].MapIcon,
            MapImage = __instance.AllMapIcons[0].MapImage,
            NameImage = __instance.AllMapIcons[0].NameImage,
        };
        __instance.AllMapIcons.Insert(3, dleksMap);

        __instance.LobbyInfoPane.InfoPaneBackground.color = new Color32(22, 167, 31, byte.MaxValue);
        __instance.StartButton.inactiveSprites.GetComponent<SpriteRenderer>().color = new Color32(11, 84, 15, byte.MaxValue);
        __instance.StartButton.activeSprites.GetComponent<SpriteRenderer>().color = new Color32(11, 84, 15, byte.MaxValue);
        __instance.StartButton.activeTextColor = Color.white;
        __instance.StartButton.inactiveTextColor = Color.white;
        __instance.GetComponentsInChildren<SpriteRenderer>(true).Where(r => r.name == "Shine").ToList().ForEach(r => r.enabled = false);
        MainMenuManagerStartPatch.SetButtonColor(__instance.EditButton);
        MainMenuManagerStartPatch.SetButtonColor(__instance.HostViewButton);

        cancelButton = UnityEngine.Object.Instantiate(__instance.StartButton, __instance.transform);
        cancelButton.name = "CancelButton";
        var cancelLabel = cancelButton.buttonText;
        cancelLabel.DestroyTranslator();
        cancelLabel.text = "";
        var cancelButtonInactiveRenderer = cancelButton.inactiveSprites.GetComponent<SpriteRenderer>();
        cancelButtonInactiveRenderer.color = new(0.8f, 0f, 0f, 1f);
        var cancelButtonActiveRenderer = cancelButton.activeSprites.GetComponent<SpriteRenderer>();
        cancelButtonActiveRenderer.color = Color.red;
        var cancelButtonInactiveShine = cancelButton.inactiveSprites.transform.Find("Shine");
        if (cancelButtonInactiveShine)
        {
            cancelButtonInactiveShine.gameObject.SetActive(false);
        }

        cancelButton.transform.localScale = __instance.StartButton.transform.localScale;
        cancelButton.activeTextColor = cancelButton.inactiveTextColor = Color.white;
        cancelButton.OnClick = new();
        cancelButton.OnClick.AddListener((UnityEngine.Events.UnityAction)(() =>
        {
            __instance.ResetStartState();
            cancelButton.gameObject.SetActive(false);
            __instance.StartButton.gameObject.SetActive(true);
        }));

        __instance.StartButton.OnClick.AddListener((UnityEngine.Events.UnityAction)(() =>
        {
            __instance.StartButton.gameObject.SetActive(false);
            cancelButton.gameObject.SetActive(true);
        }));

        cancelButton.gameObject.SetActive(false);
    }
}

[HarmonyPatch(typeof(GameStartManager), nameof(GameStartManager.Update))]
public static class GameStartManagerUpdatePatch
{
    public static void Prefix(GameStartManager __instance)
    {
        __instance.MinPlayers = 1;
    }
}
    [HarmonyPatch(typeof(IGameOptionsExtensions), nameof(IGameOptionsExtensions.GetAdjustedNumImpostors))]
    class GetAdjustedNumImpostorsPatch
    {
        public static bool Prefix(ref int __result)
        {
            __result = GameOptionsManager.Instance.CurrentGameOptions.GetInt(Int32OptionNames.NumImpostors);
            return false;
        }
    }

    [HarmonyPatch(typeof(GameStartManager), nameof(GameStartManager.BeginGame))]
    class BeginGamePatch
    {
        public static void Prefix()
        {
            if (!AmongUsClient.Instance.AmHost) return;
            if (Options.EnableRandomMap.GetBool())
            {
                List<byte> maps = new();
                if (Options.AddTheSkeld.GetBool())
                    maps.Add(0);
                if (Options.AddMiraHQ.GetBool())
                    maps.Add(1);
                if (Options.AddPolus.GetBool())
                    maps.Add(2);
                if (Options.AddDleksEht.GetBool())
                    maps.Add(3);
                if (Options.AddTheAirship.GetBool())
                    maps.Add(4);
                if (Options.AddTheFungle.GetBool())
                    maps.Add(5);
                if (maps.Count == 0)
                {
                    maps.Add(0);
                    maps.Add(1);
                    maps.Add(2);
                    maps.Add(3);
                    maps.Add(4);
                    maps.Add(5);
                }
                var rand = new System.Random();
                byte map = maps[rand.Next(0, maps.Count)];
                GameOptionsManager.Instance.CurrentGameOptions.SetByte(ByteOptionNames.MapId, map);
            }
            if (Options.CurrentGamemode == Gamemodes.PaintBattle)
                GameOptionsManager.Instance.CurrentGameOptions.SetByte(ByteOptionNames.MapId, 0);
            if (Options.CurrentGamemode is Gamemodes.Jailbreak or Gamemodes.BaseWars && GameOptionsManager.Instance.CurrentGameOptions.MapId != 0 && GameOptionsManager.Instance.CurrentGameOptions.MapId != 3)
                GameOptionsManager.Instance.CurrentGameOptions.SetByte(ByteOptionNames.MapId, 0);
            GameOptionsManager.Instance.GameHostOptions = GameOptionsManager.Instance.CurrentGameOptions;
		    GameManager.Instance.LogicOptions.SyncOptions();
        }
        public static void Postfix(GameStartManager __instance)
		{
			if (!AmongUsClient.Instance.AmHost || Main.ModdedProtocol.Value) return;
			MessageWriter msg = MessageWriter.Get(SendOption.Reliable);
			msg.StartMessage(6);
			msg.Write(AmongUsClient.Instance.GameId);
			msg.WritePacked(int.MaxValue);
            for (int i = 0; i < AmongUsClient.Instance.allObjects.allObjects.Count; i++)
            {
                if (msg.Length > 800)
                {
                    msg.EndMessage();
                    AmongUsClient.Instance.SendOrDisconnect(msg);
                    msg.Clear(SendOption.Reliable);
                    msg.StartMessage(6);
                    msg.Write(AmongUsClient.Instance.GameId);
                    msg.WritePacked(int.MaxValue);
                }
                InnerNetObject innerNetObject = AmongUsClient.Instance.allObjects.AllObjects[i];
                msg.StartMessage(4);
                msg.WritePacked(GameStartManager.Instance.LobbyPrefab.SpawnId);
                msg.WritePacked(innerNetObject.OwnerId);
                msg.Write((byte)innerNetObject.SpawnFlags);
                msg.WritePacked(1);
                msg.WritePacked(innerNetObject.NetId);
                msg.StartMessage(1);
                msg.EndMessage();
                msg.EndMessage();
                if (innerNetObject.OwnerId < -2)
                    innerNetObject.OwnerId = -2;
            }
			msg.EndMessage();
			AmongUsClient.Instance.SendOrDisconnect(msg);
			msg.Recycle();
			__instance.FinallyBegin();
		}
    }

    [HarmonyPatch(typeof(GameStartManager), nameof(GameStartManager.UpdateMapImage))]
    class UpdateMapImagePatch
    {
        public static void Postfix(GameStartManager __instance, [HarmonyArgument(0)] MapNames map)
        {
			__instance.MapImage.flipX = map == MapNames.Dleks;
        }
    }

    // https://github.com/SuperNewRoles/SuperNewRoles/blob/master/SuperNewRoles/Patches/LobbyBehaviourPatch.cs
    [HarmonyPatch(typeof(LobbyBehaviour), nameof(LobbyBehaviour.Update))]
    public class LobbyBehaviourUpdatePatch
    {
        public static void Postfix(LobbyBehaviour __instance)
        {
            Func<ISoundPlayer, bool> lobbybgm = x => x.Name.Equals("MapTheme");
            ISoundPlayer MapThemeSound = SoundManager.Instance.soundPlayers.Find(lobbybgm);
            if (Main.DisableLobbyMusic.Value)
            {
                if (MapThemeSound == null) return;
                SoundManager.Instance.StopNamedSound("MapTheme");
            }
            else
            {
                if (MapThemeSound != null) return;
                SoundManager.Instance.CrossFadeSound("MapTheme", __instance.MapTheme, 0.5f);
            }
        }
    }
}