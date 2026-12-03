using Il2CppScheduleOne.Vehicles;
using UnityEngine;

namespace Bananacar;

internal static class BananaHandling
{
    private const float WheelbaseScale = .84f;
    private const float SteeringLimit = 44f;

    internal static void Fit(LandVehicle car)
    {
        var root = car.transform;
        var wheels = car.GetComponentsInChildren<Wheel>(true);
        if (wheels.Length != 4) throw new InvalidOperationException($"Expected four donor wheels, found {wheels.Length}.");

        float front = float.NegativeInfinity;
        float rear = float.PositiveInfinity;
        foreach (var wheel in wheels)
        {
            var collider = wheel.wheelCollider;
            if (collider == null) throw new InvalidOperationException($"Missing wheel collider on {wheel.name}.");
            float z = root.InverseTransformPoint(collider.transform.TransformPoint(collider.center)).z;
            front = Mathf.Max(front, z);
            rear = Mathf.Min(rear, z);
        }
        float centre = (front + rear) * .5f;
        foreach (var wheel in wheels)
        {
            var collider = wheel.wheelCollider;
            var start = root.InverseTransformPoint(collider.transform.TransformPoint(collider.center));
            bool isFront = start.z > centre;
            var target = new Vector3(start.x + Mathf.Sign(start.x) * .085f, start.y,
                centre + (start.z - centre) * WheelbaseScale);
            var offset = root.TransformVector(target - start);
            wheel.transform.position += offset;
            if (!collider.transform.IsChildOf(wheel.transform)) collider.transform.position += offset;

            var lateral = collider.sidewaysFriction;
            lateral.stiffness *= isFront ? 1.40f : 1.25f;
            collider.sidewaysFriction = lateral;
        }

        MoveAxle(root.Find("FrontAxlePosition"), centre);
        MoveAxle(root.Find("RearAxlePosition"), centre);
        float stockSteer = car.maxSteeringAngle;
        car.maxSteeringAngle = Mathf.Max(stockSteer, SteeringLimit);
        car.steerRate = Mathf.Max(car.steerRate, 118f);
        BananacarMod.Log.Msg($"Bananacar axle spacing {(front - rear):0.00} to {(front - rear) * WheelbaseScale:0.00} m, steering {stockSteer:0.#} to {car.maxSteeringAngle:0.#} degrees.");
    }

    private static void MoveAxle(Transform marker, float centre)
    {
        if (marker == null) return;
        Vector3 point = marker.localPosition;
        point.z = centre + (point.z - centre) * WheelbaseScale;
        marker.localPosition = point;
    }
}
