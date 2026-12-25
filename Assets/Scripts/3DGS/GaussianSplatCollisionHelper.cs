using UnityEngine;

public static class GaussianSplatCollisionHelper
{
    private static readonly Collider[] OverlapBuffer = new Collider[64];

    /// <summary>
    /// Di chuyển đối tượng từ startPos tới targetPos sao cho collider của nó
    /// không đi xuyên qua bàn (Model_*, Model_Top_*), tường (Wall*, Entrance_*),
    /// sàn (Floor_*), trần hoặc các vật thể rắn khác trong scene.
    /// </summary>
    public static Vector3 MoveWithoutPenetration(
        Collider selfCol,
        Vector3 startPos,
        Vector3 targetPos,
        Quaternion targetRot,
        float floorClampY = 0f,
        Collider ignoreCollider = null,
        int maxSubSteps = 4,
        int depenIterations = 6)
    {
        if (selfCol == null)
            return targetPos;

        Vector3 delta = targetPos - startPos;
        float distance = delta.magnitude;

        // Chia nhỏ bước di chuyển khi kéo nhanh để tránh xuyên tường mỏng
        int steps = Mathf.Clamp(Mathf.CeilToInt(distance / 0.12f), 1, Mathf.Max(1, maxSubSteps));
        Vector3 curPos = startPos;

        for (int s = 1; s <= steps; s++)
        {
            Vector3 nextPos = Vector3.Lerp(startPos, targetPos, s / (float)steps);
            curPos = ResolvePenetrationsAtPose(selfCol, nextPos, targetRot, floorClampY, ignoreCollider, depenIterations);
        }

        return curPos;
    }

    /// <summary>
    /// Đẩy collider ra khỏi mọi vật cản rắn đang giao nhau tại vị trí/góc xoay cho trước.
    /// </summary>
    public static Vector3 ResolvePenetrationsAtPose(
        Collider selfCol,
        Vector3 pos,
        Quaternion rot,
        float floorClampY = 0f,
        Collider ignoreCollider = null,
        int iterations = 6)
    {
        if (selfCol == null)
            return pos;

        Transform selfTr = selfCol.transform;
        Vector3 originalPos = selfTr.position;
        Quaternion originalRot = selfTr.rotation;

        Vector3 localCenter = GetLocalBoundsCenter(selfCol);
        Vector3 worldHalfExtents = GetWorldHalfExtents(selfCol, selfTr.lossyScale) + Vector3.one * 0.06f;

        Vector3 curPos = pos;

        for (int iter = 0; iter < iterations; iter++)
        {
            Vector3 worldCenter = curPos + rot * Vector3.Scale(localCenter, selfTr.lossyScale);
            int count = Physics.OverlapBoxNonAlloc(
                worldCenter,
                worldHalfExtents,
                OverlapBuffer,
                rot,
                ~0,
                QueryTriggerInteraction.Ignore
            );

            bool movedAny = false;
            for (int i = 0; i < count; i++)
            {
                Collider other = OverlapBuffer[i];
                if (!IsValidSolidObstacle(selfCol, other, ignoreCollider))
                    continue;

                if (Physics.ComputePenetration(
                        selfCol, curPos, rot,
                        other, other.transform.position, other.transform.rotation,
                        out Vector3 sepDir, out float sepDist))
                {
                    if (sepDist > 0.0005f)
                    {
                        curPos += sepDir * (sepDist + 0.002f);
                        movedAny = true;
                    }
                }
            }

            if (!movedAny)
                break;
        }

        // Chốt an toàn chống xuyên qua mặt sàn mỏng (Floor_Museum Y = floorClampY)
        float bottomY = GetLowestPointY(selfCol, curPos, rot);
        if (bottomY < floorClampY)
        {
            curPos.y += (floorClampY - bottomY);
        }

        // Đảm bảo không làm lệch transform ngoài ý muốn nếu caller tự gán sau
        selfTr.position = originalPos;
        selfTr.rotation = originalRot;

        return curPos;
    }

    private static bool IsValidSolidObstacle(Collider selfCol, Collider other, Collider ignoreCollider)
    {
        if (other == null || !other.enabled || other.isTrigger)
            return false;
        if (other == selfCol || other == ignoreCollider)
            return false;
        if (other.transform.IsChildOf(selfCol.transform) || selfCol.transform.IsChildOf(other.transform))
            return false;
        // Không đẩy vật thể ra khỏi CharacterController của người chơi khi đang cầm
        if (other is CharacterController)
            return false;
        return true;
    }

    private static Vector3 GetLocalBoundsCenter(Collider col)
    {
        if (col is BoxCollider bc)
            return bc.center;
        if (col is SphereCollider sc)
            return sc.center;
        if (col is CapsuleCollider cc)
            return cc.center;
        if (col is MeshCollider mc && mc.sharedMesh != null)
            return mc.sharedMesh.bounds.center;
        return Vector3.zero;
    }

    private static Vector3 GetWorldHalfExtents(Collider col, Vector3 lossyScale)
    {
        Vector3 absScale = new Vector3(Mathf.Abs(lossyScale.x), Mathf.Abs(lossyScale.y), Mathf.Abs(lossyScale.z));
        if (col is BoxCollider bc)
            return Vector3.Scale(bc.size * 0.5f, absScale);
        if (col is SphereCollider sc)
            return Vector3.one * (sc.radius * Mathf.Max(absScale.x, Mathf.Max(absScale.y, absScale.z)));
        if (col is MeshCollider mc && mc.sharedMesh != null)
            return Vector3.Scale(mc.sharedMesh.bounds.extents, absScale);
        return col.bounds.extents;
    }

    private static float GetLowestPointY(Collider col, Vector3 pos, Quaternion rot)
    {
        Vector3 scale = col.transform.lossyScale;
        Vector3 centerLocal;
        Vector3 extLocal;

        if (col is BoxCollider bc)
        {
            centerLocal = bc.center;
            extLocal = bc.size * 0.5f;
        }
        else if (col is MeshCollider mc && mc.sharedMesh != null)
        {
            centerLocal = mc.sharedMesh.bounds.center;
            extLocal = mc.sharedMesh.bounds.extents;
        }
        else
        {
            return pos.y - col.bounds.extents.y;
        }

        Vector3 scaledCenter = Vector3.Scale(centerLocal, scale);
        Vector3 scaledExt = new Vector3(
            Mathf.Abs(extLocal.x * scale.x),
            Mathf.Abs(extLocal.y * scale.y),
            Mathf.Abs(extLocal.z * scale.z)
        );

        Vector3 worldCenter = pos + rot * scaledCenter;
        Vector3 right = rot * Vector3.right;
        Vector3 up = rot * Vector3.up;
        Vector3 forward = rot * Vector3.forward;

        float projectedHalfY =
            Mathf.Abs(right.y) * scaledExt.x +
            Mathf.Abs(up.y) * scaledExt.y +
            Mathf.Abs(forward.y) * scaledExt.z;

        return worldCenter.y - projectedHalfY;
    }
}
