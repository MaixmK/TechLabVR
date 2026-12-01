using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

// Tracks actual XRI selections, not keyboard shortcuts or a simulated counter.
public class ServiceTask : MonoBehaviour
{
    public XRGrabInteractable servicePart;
    public XRSocketInteractor socket;
    public TextMesh statusText;
    public Renderer indicator;
    public Material waitingMaterial;
    public Material successMaterial;
    private bool wasDocked;
    private bool everGrabbed;

    void Update()
    {
        if (!servicePart || !socket || !statusText) return;
        bool docked = false;
        foreach (var selected in socket.interactablesSelected)
            if (object.ReferenceEquals(selected, servicePart)) { docked = true; break; }
        if (servicePart.isSelected && !docked) everGrabbed = true;
        statusText.text = docked ? "MODULE INSTALLED\nService complete" : everGrabbed ?
            "Place the blue module\nin the green socket" : "Pick up the blue module\nGrip to hold / release to drop";
        if (indicator) indicator.sharedMaterial = docked ? successMaterial : waitingMaterial;
        if (docked && !wasDocked) Debug.Log("TechLab: service module installed in XR Socket Interactor.");
        if (!docked && wasDocked) Debug.Log("TechLab: module removed from socket.");
        wasDocked = docked;
    }
}
