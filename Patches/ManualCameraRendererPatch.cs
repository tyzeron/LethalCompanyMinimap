// ----------------------------------------------------------------------
// Copyright (c) Tyzeron. All Rights Reserved.
// Licensed under the GNU Affero General Public License, Version 3
// ----------------------------------------------------------------------

using GameNetcodeStuff;
using HarmonyLib;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.AI;
using System.Collections.Generic;

namespace LethalCompanyMinimap.Patches
{
    [HarmonyPatch(typeof(ManualCameraRenderer))]
    internal class ManualCameraRendererPatch
    {
        private static Vector3 defaultEulerAngles = new Vector3(90, 315, 0);
        //Add Private Statics for Exit Path
        private static readonly List<GameObject> exitDots = new List<GameObject>();
        private static Material dotMaterial;
        private static int dotLayer = -1;
        private static float nextPathUpdate;
        private static readonly NavMeshPath navPath = new NavMeshPath();

        [HarmonyPatch("Update")]
        [HarmonyPostfix]
        static void MapCameraAlwaysEnabledPatch(
            ref Camera ___mapCamera, ref PlayerControllerB ___targetedPlayer, //ref Light ___mapCameraLight,
            ref Transform ___shipArrowPointer, GameObject ___shipArrowUI,
            ref Image ___compassRose, ref bool ___enableHeadMountedCam)
        {
            if (___mapCamera != null && MinimapMod.minimapGUI != null)
            {
                // Ensure that the Map camera is always being updated even when outside the ship
                ___mapCamera.enabled = true;

                // Adjust the Minimap Zoom level based on user's Minimap settings
                if (___mapCamera.orthographicSize != MinimapMod.minimapGUI.minimapZoom)
                {
                    ___mapCamera.orthographicSize = MinimapMod.minimapGUI.minimapZoom;
                }

                // Sync the Minimap rotation with where the target player is facing if auto-rotate is on
                if (MinimapMod.minimapGUI.autoRotate && ___targetedPlayer != null)
                {
                    ___mapCamera.transform.eulerAngles = new Vector3(
                        defaultEulerAngles.x,
                        ___targetedPlayer.transform.eulerAngles.y,
                        defaultEulerAngles.z
                    );
                }
                else if (___mapCamera.transform.eulerAngles != defaultEulerAngles)
                {
                    ___mapCamera.transform.eulerAngles = defaultEulerAngles;
                }

                // Rotate Terminal Code labels based on the map orientation
                foreach (TerminalAccessibleObject terminalObject in Object.FindObjectsOfType<TerminalAccessibleObject>())
                {
                    terminalObject.mapRadarObject.transform.eulerAngles = new Vector3(
                        defaultEulerAngles.x,
                        ___mapCamera.transform.eulerAngles.y,
                        defaultEulerAngles.z
                    );
                }

                // Rotate Compass icon based on the map orientation
                ___compassRose.rectTransform.localEulerAngles = new Vector3(
                    0f,
                    0f,
                    ___mapCamera.transform.eulerAngles.y
                );
            }

            // Deprecated since update v70
            /*
            if (___mapCameraLight != null && ___targetedPlayer != null)
            {
                // Ensure the map spotlight is always enabled
                ___mapCameraLight.enabled = ___targetedPlayer.isInsideFactory;

                // Hide the spotlight map from player's camera
                if (GameNetworkManager.Instance != null && GameNetworkManager.Instance.localPlayerController != null)
                {
                    ___mapCameraLight.cullingMask = ~GameNetworkManager.Instance.localPlayerController.gameplayCamera.cullingMask;
                }
            }
            */

            if (___shipArrowPointer != null && ___shipArrowUI != null && ___targetedPlayer != null && MinimapMod.minimapGUI != null)
            {
                // Handle and toggle the arrow pointing to the ship based on the user's mod settings
                if (MinimapMod.minimapGUI.showShipArrow && !___targetedPlayer.isInsideFactory
                    && Vector3.Distance(___targetedPlayer.transform.position, StartOfRound.Instance.elevatorTransform.transform.position) > 16f)
                {
                    if (StartOfRound.Instance != null)
                    {
                        ___shipArrowPointer.LookAt(StartOfRound.Instance.elevatorTransform);
                    }
                    int arrowOffset = MinimapMod.minimapGUI.autoRotate ? 45 : 0;
                    ___shipArrowPointer.eulerAngles = new Vector3(0f, ___shipArrowPointer.eulerAngles.y + arrowOffset, 0f);
                    ___shipArrowUI.SetActive(value: true);
                }
                else
                {
                    ___shipArrowUI.SetActive(value: false);
                }
            }

            if (___compassRose != null && MinimapMod.minimapGUI != null)
            {
                // Toggle the compass icon based on the user's mod settings
                if (!StartOfRound.Instance.inShipPhase)
                {
                    if (MinimapMod.minimapGUI.showCompass != ___compassRose.enabled)
                    {
                        ___compassRose.enabled = MinimapMod.minimapGUI.showCompass;
                    }
                }
                else if (___compassRose.enabled == true)
                {
                    ___compassRose.enabled = false;
                }
            }

            if (MinimapMod.minimapGUI != null && !StartOfRound.Instance.inShipPhase && MinimapMod.minimapGUI.showHeadCam != ___enableHeadMountedCam)
            {
                // Toggle the target player's head-mounted camera based on the user's mod settings
                ___enableHeadMountedCam = MinimapMod.minimapGUI.showHeadCam;
            }
            else if (___enableHeadMountedCam == true)
            {
                ___enableHeadMountedCam = false;
            }
            UpdateExitPath(___mapCamera, ___targetedPlayer);
        }

        [HarmonyPatch("LateUpdate")]
        [HarmonyPostfix]
        static void HideHeadCamPlaceholderPatch(ref Image ___localPlayerPlaceholder)
        {
            if (___localPlayerPlaceholder != null && MinimapMod.minimapGUI != null)
            {
                // Hide the head-mounted camera placeholder image if the user set it in the mod settings
                if (MinimapMod.minimapGUI.showHeadCam == false && ___localPlayerPlaceholder.enabled == true)
                {
                    ___localPlayerPlaceholder.enabled = MinimapMod.minimapGUI.showHeadCam;
                }
            }
        }

        [HarmonyPatch("updateMapTarget")]
        [HarmonyPrefix]
        static bool RadarMapSwitchTargetPatch(int setRadarTargetIndex, ref int ___targetTransformIndex, ref IEnumerator __result)
        {
            if (MinimapMod.minimapGUI == null) return true;
            
            MinimapMod.minimapGUI.realPlayerIndex = setRadarTargetIndex;

            // We don't run updateMapTarget if freezePlayerIndex setting is True
            if (MinimapMod.minimapGUI.freezePlayerIndex == true)
            {
                MinimapMod.minimapGUI.SetMinimapTarget(MinimapMod.minimapGUI.playerIndex);
                __result = DoNothingCoroutine();
                return false;
            }
            MinimapMod.minimapGUI.playerIndex = ___targetTransformIndex;
            return true;
        }

        private static IEnumerator DoNothingCoroutine()
        {
            yield break;
        }

        [HarmonyPatch(nameof(ManualCameraRenderer.RemoveTargetFromRadar))]
        [HarmonyPostfix]
        static void RemoveTargetFromMapPatch()
        {
            // We need to manually switch to next target because of our RadarMapSwitchTargetPatch
            if (MinimapMod.minimapGUI != null && MinimapMod.minimapGUI.freezePlayerIndex == true)
            {
                MinimapMod.minimapGUI.SwitchTarget();
            }
        }

        [HarmonyPatch(nameof(ManualCameraRenderer.SwitchRadarTargetForward))]
        [HarmonyPrefix]
        static bool DontSwitchTargetForwardPatch()
        {
            // Dont switch radar target if freezePlayerIndex setting is True
            if (MinimapMod.minimapGUI != null && MinimapMod.minimapGUI.freezePlayerIndex == true)
            {
                return false;
            }
            return true;
        }
        //Draws Dot Exit Line Similar to the Terminal
        static void EnsureDots(Camera mapCamera)
        {
            if (dotMaterial != null)
                return;
            //Draws with HDRP if possible, otherwise with Sprites. 
            dotLayer = MapOnlyLayer(mapCamera);
            Shader shader = Shader.Find("HDRP/Unlit");
            if (shader == null)
                shader = Shader.Find("Sprites/Default");
            //Defines Material and Color. 
            dotMaterial = new Material(shader);
            Color color = new Color(0.25f, 0.5f, 1f, 1f);
            dotMaterial.SetColor("_UnlitColor", color);
            dotMaterial.SetColor("_BaseColor", color);
        }
        //Hides dots if dot is not null
        static void HideDots()
        {
            foreach (GameObject dot in exitDots)
            {
                if (dot != null)
                    dot.SetActive(false);
            }
        }
        //Draws dots from players to Exit
        static void PlaceDots(Vector3[] corners)
        {
            const float spacing = 3.5f;
            const float diameter = 1.1f;
            int count = 0;
            float untilNext = spacing;

            for (int i = 1; i < corners.Length; i++)
            {
                Vector3 from = corners[i - 1];
                Vector3 to = corners[i];
                float segment = Vector3.Distance(from, to);
                if (segment < 0.01f)
                    continue;

                Vector3 step = (to - from) / segment;
                float remaining = segment;
                while (remaining >= untilNext)
                {
                    from += step * untilNext;
                    remaining -= untilNext;
                    untilNext = spacing;

                    while (exitDots.Count <= count)
                    {
                        GameObject dot = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                        UnityEngine.Object.Destroy(dot.GetComponent<SphereCollider>());
                        dot.name = "MinimapExitDot";
                        dot.layer = dotLayer;
                        dot.transform.localScale = Vector3.one * diameter;
                        dot.GetComponent<Renderer>().sharedMaterial = dotMaterial;
                        exitDots.Add(dot);
                    }

                    exitDots[count].transform.position = from + Vector3.up * 0.25f;
                    exitDots[count].SetActive(true);
                    count++;
                }

                untilNext -= remaining;
            }

            for (int i = count; i < exitDots.Count; i++)
                exitDots[i].SetActive(false);
        }
        // Pick a layer the map camera sees and the player camera does not.
        static int MapOnlyLayer(Camera mapCamera)
        {
            int mapOnly = mapCamera.cullingMask;
            if (GameNetworkManager.Instance != null &&
                GameNetworkManager.Instance.localPlayerController != null &&
                GameNetworkManager.Instance.localPlayerController.gameplayCamera != null)
            {
                mapOnly &= ~GameNetworkManager.Instance.localPlayerController.gameplayCamera.cullingMask;
            }
            if (mapOnly == 0)
                return 0;

            int layer = 0;
            while ((mapOnly & 1) == 0)
            {
                mapOnly >>= 1;
                layer++;
            }
            return layer;
        }
        // Recalculate every half second and keep the shortest walk to an inside door.
        static void UpdateExitPath(Camera mapCamera, PlayerControllerB player)
        {
            if (mapCamera == null)
                return;

            EnsureDots(mapCamera);

            if (MinimapMod.minimapGUI == null || !MinimapMod.minimapGUI.showExitPath ||
                player == null || !player.isInsideFactory ||
                StartOfRound.Instance == null || StartOfRound.Instance.inShipPhase)
            {
                HideDots();
                return;
            }

            if (Time.time < nextPathUpdate && exitDots.Count > 0 && exitDots[0].activeSelf)
                return;
            nextPathUpdate = Time.time + 0.5f;

            Vector3 from = player.transform.position;
            if (NavMesh.SamplePosition(from, out NavMeshHit fromHit, 5f, NavMesh.AllAreas))
                from = fromHit.position;

            EntranceTeleport[] doors = UnityEngine.Object.FindObjectsOfType<EntranceTeleport>();
            float bestLength = float.MaxValue;
            Vector3[] bestCorners = null;
            // Every inside door, main entrance and fire exits. Skip the outside copies.
            foreach (EntranceTeleport door in doors)
            {
                if (door == null || door.isEntranceToBuilding)
                    continue;

                Vector3 to = door.transform.position;
                if (NavMesh.SamplePosition(to, out NavMeshHit toHit, 8f, NavMesh.AllAreas))
                    to = toHit.position;

                if (!NavMesh.CalculatePath(from, to, NavMesh.AllAreas, navPath))
                    continue;
                if (navPath.status != NavMeshPathStatus.PathComplete || navPath.corners.Length < 2)
                    continue;

                float length = 0f;
                for (int i = 1; i < navPath.corners.Length; i++)
                    length += Vector3.Distance(navPath.corners[i - 1], navPath.corners[i]);
                if (length >= bestLength)
                    continue;

                bestLength = length;
                bestCorners = new Vector3[navPath.corners.Length];
                System.Array.Copy(navPath.corners, bestCorners, bestCorners.Length);
            }

            if (bestCorners == null)
            {
                HideDots();
                return;
            }

            PlaceDots(bestCorners);
        }
    }
}
