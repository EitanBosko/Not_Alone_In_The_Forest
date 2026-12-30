using System.Collections.Generic;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.XR;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Simulation;

/// <summary>
/// Raises the camera to standing eye height when testing with the XR Interaction Simulator,
/// which starts at floor level. Does nothing in builds or when a real headset is tracking,
/// because floor-level tracking already supplies the real height.
/// </summary>
[RequireComponent(typeof(XROrigin))]
public class SimulatedEyeHeight : MonoBehaviour
{
    [SerializeField, Tooltip("Eye height in metres, used only with the simulator in the Editor.")]
    float eyeHeight = 1.6f;

    void Start()
    {
        if (!Application.isEditor || XRInteractionSimulator.instance == null || IsRealTrackingRunning())
            return;

        var offset = GetComponent<XROrigin>().CameraFloorOffsetObject.transform;
        var position = offset.localPosition;
        position.y = eyeHeight;
        offset.localPosition = position;
    }

    static bool IsRealTrackingRunning()
    {
        var subsystems = new List<XRInputSubsystem>();
        SubsystemManager.GetSubsystems(subsystems);
        return subsystems.Exists(s => s.running);
    }
}
