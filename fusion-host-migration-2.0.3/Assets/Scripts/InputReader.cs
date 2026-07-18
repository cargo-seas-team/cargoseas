using Fusion;
using Fusion.Samples.HostMigration;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class InputReader : NetworkBehaviour
{
    private PlayerInput currentInput;

    private FPSPlayerController currentPlayer;

    // Update is called once per frame
    public override void FixedUpdateNetwork()
    {
        currentInput = new PlayerInput();
        if(currentPlayer)
            currentInput = currentPlayer.GetPreviousInput();
    }

    public PlayerInput GetInput()
    {
        return currentInput;
    }

    public void AssignPlayer(PlayerInventory.PlayerHand hand, PlayerInventory inventory, FPSPlayerController player)
    {
        currentPlayer = player;
    }

    public void UnassignPlayer()
    {
        currentPlayer = null;
    }
}
