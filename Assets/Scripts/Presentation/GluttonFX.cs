using System.Collections;
using UnityEngine;

/// <summary>
/// [포식] 연출 — 뱃속에 삼킨 태엽을 가시처럼 뱉는다.
/// 입에서 태엽 스프링이 몇 개 튀어나와 포물선을 그리며 날아가 상대에게 꽂히고 불똥이 튄다.
/// </summary>
public static class GluttonFX
{
    /// <summary>mouth → target으로 태엽 가시 count개 (조금씩 시차를 두고). 마지막 가시가 꽂힐 때까지 기다린다</summary>
    public static IEnumerator Spit(Vector3 mouth, Vector3 target, int count, Color color)
    {
        const float flight = 0.32f, gap = 0.06f;
        ClashSpark.Burst(mouth, color, 10, 3f);
        for (int i = 0; i < count; i++)
        {
            Vector3 spread = new Vector3(0f, Random.Range(-0.35f, 0.35f), Random.Range(-0.3f, 0.3f));
            Spawn(mouth, target + spread, flight, 0.25f + 0.15f * i, color);
            yield return new WaitForSeconds(gap);
        }
        yield return new WaitForSeconds(flight);
    }

    private static void Spawn(Vector3 from, Vector3 to, float time, float height, Color color)
    {
        GameObject go = new GameObject("GluttonSpring");
        go.transform.position = from;
        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = SigArt.SpriteOf(SigArt.Spring(), new Vector2(0.5f, 0.5f));
        sr.sharedMaterial = SigArt.PropMaterial();
        sr.color = Color.Lerp(Color.white, color, 0.35f);
        sr.sortingOrder = 26;
        go.transform.localScale = Vector3.one * 0.55f;
        Flight f = go.AddComponent<Flight>();
        f.from = from; f.to = to; f.time = time; f.height = height; f.color = color;
        Object.Destroy(go, 3f);   // 혹시 못 치워도 스스로 사라진다
    }

    /// <summary>포물선 비행 + 빙글빙글 + 카메라를 바라봄. 닿으면 불똥과 함께 사라진다</summary>
    private class Flight : MonoBehaviour
    {
        public Vector3 from, to;
        public float time, height;
        public Color color;
        private float t, roll;

        void LateUpdate()
        {
            t += Time.deltaTime / Mathf.Max(0.01f, time);
            float k = Mathf.Clamp01(t);
            transform.position = Vector3.Lerp(from, to, k) + Vector3.up * (4f * height * k * (1f - k));
            roll += 900f * Time.deltaTime;
            Camera cam = Camera.main;
            if (cam != null) transform.rotation = cam.transform.rotation * Quaternion.Euler(0f, 0f, roll);
            if (t >= 1f)
            {
                ClashSpark.Burst(to, color, 8, 3.5f);
                Destroy(gameObject);
            }
        }
    }
}
