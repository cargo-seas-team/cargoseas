using Fusion;
using Fusion.Samples.HostMigration;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class ViewSwitcher : NetworkBehaviour
{
    //the camera position associated with using this viewswitcher
    public Transform activeCameraPosition;
    //the "default" camera position
    public Transform inactiveCameraPosition;

    private GameObject currentPlayerCam = null;

    /// <summary>
    /// Switches the player's camera between belonging to "activeCameraPosition" and the player's standard camera position.
    /// </summary>
    /// <param name="thisView"></param>
    public void SwitchView(bool thisView, GameObject playerCam)
    {
        if (thisView)
        {
            //move player cam to activeCameraPosition
            playerCam.transform.parent = activeCameraPosition;
            //TODO - can make these "tween" in and out of location in future
            playerCam.transform.localPosition = Vector3.zero;
            playerCam.transform.localRotation = Quaternion.identity;
        }
        else 
        {
            //enable player cam, disable boat cam
            playerCam.transform.parent = inactiveCameraPosition;
            playerCam.transform.localPosition = Vector3.zero;
            playerCam.transform.localRotation = Quaternion.identity;
        }
    }

    public void SwitchToActiveView(PlayerInventory.PlayerHand hand, PlayerInventory inventory, FPSPlayerController controller)
    {
        //get player camera transform parent, object
        var playerCameraPos = controller.GetCamera();
        
        //set inactiveCameraPosition and currentPlayerCam accordingly
        inactiveCameraPosition = playerCameraPos.Item1;
        currentPlayerCam = playerCameraPos.Item2;

        //switch the view to this ViewSwitcher's perspective
        SwitchView(true, playerCameraPos.Item2);
    }

    public void SwitchToPlayerView(PlayerInventory.PlayerHand hand, PlayerInventory inventory, FPSPlayerController controller)
    {
        if (!currentPlayerCam) return;

        SwitchView(false, currentPlayerCam);

        inactiveCameraPosition = null;
        currentPlayerCam = null;
    }
}
