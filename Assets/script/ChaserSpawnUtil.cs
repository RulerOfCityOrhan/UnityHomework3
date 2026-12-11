using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

// Rakipler için bake edilmiş NavMesh üzerinden doğma noktası bulur.
// NavMesh üçgenleri bir kere okunur; oyuncudan belli uzaklıktaki üçgenlerden
// rastgele bir nokta seçilir, oyuncunun göremeyeceği ve oyuncuya yolu olan bir nokta aranır.
public static class ChaserSpawnUtil
{
    private struct Tri
    {
        public Vector3 a, b, c;
        public float area;
    }

    private static List<Tri> _tris;
    private static readonly List<int> _candidates = new List<int>();
    private static NavMeshPath _path;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        _tris = null;
        _path = null;
    }

    private static void BuildTriangles()
    {
        NavMeshTriangulation t = NavMesh.CalculateTriangulation();
        _tris = new List<Tri>(t.indices.Length / 3);

        for (int i = 0; i + 2 < t.indices.Length; i += 3)
        {
            Vector3 a = t.vertices[t.indices[i]];
            Vector3 b = t.vertices[t.indices[i + 1]];
            Vector3 c = t.vertices[t.indices[i + 2]];
            float area = Vector3.Cross(b - a, c - a).magnitude * 0.5f;
            if (area < 0.5f) continue; // çok küçük parçaları atla

            _tris.Add(new Tri { a = a, b = b, c = c, area = area });
        }
    }

    /// <summary>
    /// Oyuncudan minDist-maxDist uzaklıkta, NavMesh üzerinde, oyuncuya yolu olan bir nokta bulur.
    /// Nokta oyuncunun arkasında olmalı (en fazla behindAngle derece sapma) ve rakip oyuncuya arkadan yaklaşmalı.
    /// Önce oyuncunun göremeyeceği (arada bina olan) bir nokta arar; bulamazsa görünürlük şartını,
    /// o da olmazsa en son "arkada" şartını bırakır.
    /// </summary>
    public static bool TryFindSpawn(Vector3 playerPos, Vector3 playerForward, Vector3 eyePos, int agentTypeID,
                                    float minDist, float maxDist,
                                    out Vector3 position, out Quaternion rotation, float behindAngle = 60f)
    {
        playerForward.y = 0f;
        if (playerForward.sqrMagnitude < 0.0001f) playerForward = Vector3.forward;
        playerForward.Normalize();
        float behindCos = Mathf.Cos(behindAngle * Mathf.Deg2Rad);
        position = Vector3.zero;
        rotation = Quaternion.identity;

        if (_tris == null) BuildTriangles();
        if (_path == null) _path = new NavMeshPath();
        if (_tris.Count == 0) return false;

        NavMeshQueryFilter filter = new NavMeshQueryFilter { agentTypeID = agentTypeID, areaMask = NavMesh.AllAreas };

        // Oyuncunun NavMesh üzerindeki noktası (yol kontrolü için)
        Vector3 playerOnMesh = playerPos;
        if (NavMesh.SamplePosition(playerPos, out NavMeshHit playerHit, 5f, filter)) playerOnMesh = playerHit.position;

        // Mesafe aralığına giren üçgenler
        _candidates.Clear();
        float totalArea = 0f;
        for (int i = 0; i < _tris.Count; i++)
        {
            Tri t = _tris[i];
            float da = FlatDistance(t.a, playerPos), db = FlatDistance(t.b, playerPos), dc = FlatDistance(t.c, playerPos);
            float near = Mathf.Min(da, Mathf.Min(db, dc));
            float far = Mathf.Max(da, Mathf.Max(db, dc));
            if (near > maxDist || far < minDist) continue;

            _candidates.Add(i);
            totalArea += t.area;
        }
        if (_candidates.Count == 0) return false;

        // 1. tur: arkada + görünmez. 2. tur: arkada. 3. tur: herhangi bir yer (son çare).
        for (int pass = 0; pass < 3; pass++)
        {
            bool requireHidden = pass == 0;
            bool requireBehind = pass < 2;

            for (int attempt = 0; attempt < 40; attempt++)
            {
                Vector3 p = RandomPointInTri(_tris[PickWeighted(totalArea)]);

                if (!NavMesh.SamplePosition(p, out NavMeshHit hit, 2f, filter)) continue;
                p = hit.position;

                float d = FlatDistance(p, playerPos);
                if (d < minDist || d > maxDist) continue;

                // Nokta oyuncunun arkasında mı?
                Vector3 fromPlayer = p - playerPos;
                fromPlayer.y = 0f;
                if (requireBehind && Vector3.Dot(-playerForward, fromPlayer.normalized) < behindCos) continue;

                if (requireHidden && IsVisible(eyePos, p + Vector3.up)) continue;

                if (!NavMesh.CalculatePath(p, playerOnMesh, filter, _path)) continue;
                if (_path.status != NavMeshPathStatus.PathComplete || _path.corners.Length < 2) continue;

                // En kısa yolun uzunluğu da mesafe sınırı içinde olmalı (bütün turlarda zorunlu).
                // Kuş uçuşu yakın ama yolun/bloğun öbür tarafında kalan noktaları eler.
                float pathLength = PathLength(_path.corners);
                if (pathLength < minDist || pathLength > maxDist) continue;

                // Rakip oyuncuya arkadan mı yaklaşacak? (yolun son parçası oyuncunun baktığı yönde olmalı)
                if (requireBehind)
                {
                    Vector3[] c = _path.corners;
                    Vector3 lastLeg = c[c.Length - 1] - c[c.Length - 2];
                    lastLeg.y = 0f;
                    if (lastLeg.sqrMagnitude > 0.01f && Vector3.Dot(lastLeg.normalized, playerForward) < 0.3f) continue;
                }

                Vector3 dir = _path.corners[1] - _path.corners[0];
                dir.y = 0f;
                if (dir.sqrMagnitude < 0.01f) dir = playerPos - p;
                dir.y = 0f;
                if (dir.sqrMagnitude < 0.01f) dir = Vector3.forward;

                position = p;
                rotation = Quaternion.LookRotation(dir.normalized, Vector3.up);
                return true;
            }
        }
        return false;
    }

    private static float PathLength(Vector3[] corners)
    {
        float length = 0f;
        for (int i = 1; i < corners.Length; i++) length += Vector3.Distance(corners[i - 1], corners[i]);
        return length;
    }

    private static int PickWeighted(float totalArea)
    {
        float r = Random.value * totalArea;
        for (int i = 0; i < _candidates.Count; i++)
        {
            r -= _tris[_candidates[i]].area;
            if (r <= 0f) return _candidates[i];
        }
        return _candidates[_candidates.Count - 1];
    }

    private static Vector3 RandomPointInTri(Tri t)
    {
        float r1 = Mathf.Sqrt(Random.value);
        float r2 = Random.value;
        return (1f - r1) * t.a + r1 * (1f - r2) * t.b + r1 * r2 * t.c;
    }

    // Arada statik bir engel (bina vb.) yoksa nokta görünür sayılır. Arabalar (Rigidbody'li) engel sayılmaz.
    private static bool IsVisible(Vector3 from, Vector3 to)
    {
        Vector3 dir = to - from;
        RaycastHit[] hits = Physics.RaycastAll(from, dir.normalized, dir.magnitude, ~0, QueryTriggerInteraction.Ignore);
        foreach (RaycastHit h in hits)
        {
            if (h.collider.attachedRigidbody == null) return false;
        }
        return true;
    }

    private static float FlatDistance(Vector3 a, Vector3 b)
    {
        a.y = 0f;
        b.y = 0f;
        return Vector3.Distance(a, b);
    }
}
