using System.Collections.Generic;
using UnityEngine;

public class WeldedGroupController : MonoBehaviour
{
    public List<Floor> memberFloors = new List<Floor>();
    private Rigidbody2D groupRb;

    public Rigidbody2D GroupRigidbody => groupRb;
    private float spawnGraceTimer = 0.3f;
    public void ResetGraceTimer()
    {
        spawnGraceTimer = 0.3f;
    }

    public void InitializeGroup(List<Floor> floors, float totalMass)
    {
        memberFloors = new List<Floor>(floors);

        // Вычисляем реальный центр масс с учётом веса каждого этажа
        Vector3 weightedCenter = Vector3.zero;
        float sumMass = 0f;
        foreach (Floor f in memberFloors)
        {
            if (f != null)
            {
                weightedCenter += f.transform.position * f.BaseMass;
                sumMass += f.BaseMass;
            }
        }
        if (sumMass > 0f) weightedCenter /= sumMass;
        transform.position = weightedCenter;

        groupRb = gameObject.AddComponent<Rigidbody2D>();
        groupRb.mass = Mathf.Max(1f, totalMass);
        groupRb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
        groupRb.linearDamping = 2.0f;   // Гасит микро-тряску и паразитное скольжение
        groupRb.angularDamping = 2.5f;  // Убирает нервное дёрганье при стыковке

        foreach (Floor f in memberFloors)
        {
            if (f == null) continue;

            if (f.TryGetComponent<Rigidbody2D>(out var childRb))
            {
                Destroy(childRb);
            }

            f.transform.SetParent(transform, true);
            f.SetWeldedGroup(this);
        }

        groupRb.centerOfMass = Vector2.zero;
    }

    private void Update()
    {
        if (groupRb == null || groupRb.isKinematic) return;

        if (spawnGraceTimer > 0f)
        {
            spawnGraceTimer -= Time.deltaTime;
            return;
        }

        float currentAngle = transform.eulerAngles.z;
        if (currentAngle > 180f) currentAngle -= 360f;

        if (Mathf.Abs(currentAngle) > 3.0f || DisasterManager.IsEarthquakeActive)
        {
            if (groupRb.constraints != RigidbodyConstraints2D.None)
            {
                groupRb.constraints = RigidbodyConstraints2D.None;
            }
        }
        else
        {
            if (groupRb.linearVelocity.magnitude < 0.05f && Mathf.Abs(groupRb.angularVelocity) < 0.05f)
            {
                if (groupRb.constraints != RigidbodyConstraints2D.FreezePositionX)
                {
                    groupRb.constraints = RigidbodyConstraints2D.FreezePositionX;
                }
            }
            else if (groupRb.linearVelocity.y < -0.1f)
            {
                if (groupRb.constraints != RigidbodyConstraints2D.None)
                {
                    groupRb.constraints = RigidbodyConstraints2D.None;
                }
            }
        }
    }
}
