using UnityEngine;
using System.Collections;

public class PlayerShot : MonoBehaviour
{
    public static event System.Action OnPlayerFired;
    public static event System.Action OnAmmoEmpty;

    [Header("Shooting Settings")]
    [SerializeField] private float damage = 20f;
    [SerializeField] private float shootRange = 100f;
    [SerializeField] private Camera mainCamera;
    [Tooltip("발사 간 최소 대기 시간(초). 값이 클수록 연사 속도가 느려짐")]
    [SerializeField] private float fireDelay = 0.2f;

    [Header("Ammo Settings")]
    [SerializeField] private int maxAmmo = 5;
    [SerializeField] private int currentAmmo;
    [SerializeField] private float reloadTime = 1.5f;
    private bool isReloading = false;

    [Header("Effects")]
    [SerializeField] private ParticleSystem muzzleFlash;
    [SerializeField] private GameObject hitEffectPrefab;

    [Header("UI")]
    [SerializeField] private AmmoUI ammoUI;

    [Header("Sound Settings")]
    [SerializeField] private AudioSource audioSource;
    [SerializeField] private AudioClip shootSound;
    [SerializeField] private AudioClip reloadSound;
    [SerializeField] private AudioClip emptySound;

    [Header("Gun Animation")]
    [SerializeField] private Transform gunTransform;
    [SerializeField] private Vector3 magazineOutPosition = new Vector3(0.2f, -0.8f, 0);
    [SerializeField] private Vector3 magazineOutRotation = new Vector3(-30f, 15f, -10f);
    [SerializeField] private float magazineOutTime = 0.3f;
    [SerializeField] private float magazineSwapTime = 0.4f;
    [SerializeField] private Vector3 magazineInPosition = new Vector3(0, -0.3f, 0);
    [SerializeField] private Vector3 magazineInRotation = new Vector3(-10f, 0, 0);
    [SerializeField] private float magazineInTime = 0.3f;
    [SerializeField] private Vector3 slideBackPosition = new Vector3(0, 0.1f, -0.15f);
    [SerializeField] private float slideBackTime = 0.15f;
    [SerializeField] private float slideForwardTime = 0.15f;
    [SerializeField] private float returnTime = 0.2f;

    private Vector3 originalGunPosition;
    private Quaternion originalGunRotation;
    private float lastFireTime = -999f;

    void Start()
    {
        currentAmmo = maxAmmo;

        if (mainCamera == null)
            mainCamera = Camera.main;

        if (audioSource == null)
            audioSource = GetComponent<AudioSource>();

        if (gunTransform != null)
        {
            originalGunPosition = gunTransform.localPosition;
            originalGunRotation = gunTransform.localRotation;
        }

        if (muzzleFlash != null)
        {
            muzzleFlash.Stop();
            var main = muzzleFlash.main;
            main.playOnAwake = false;
        }

        if (ammoUI != null)
        {
            ammoUI.UpdateAmmoDisplay(currentAmmo, maxAmmo);
        }
    }

    void Update()
    {
        if (isReloading)
            return;

        if (Input.GetMouseButtonDown(0))
        {
            Shoot();
        }

        if (Input.GetKeyDown(KeyCode.R))
        {
            StartReload();
        }
    }

    void Shoot()
    {
        if (Time.time - lastFireTime < fireDelay)
            return;

        if (currentAmmo <= 0)
        {
            Debug.Log("탄약이 없습니다!");
            if (audioSource != null && emptySound != null)
                audioSource.PlayOneShot(emptySound);
            OnAmmoEmpty?.Invoke();
            return;
        }

        lastFireTime = Time.time;

        if (audioSource != null && shootSound != null)
            audioSource.PlayOneShot(shootSound);

        currentAmmo--;
        OnPlayerFired?.Invoke();

        if (ammoUI != null)
            ammoUI.UpdateAmmoDisplay(currentAmmo, maxAmmo);

        // 커서가 화면 중앙에 잠겨있으므로(PlayerController), 화면 중앙(카메라 정면) 기준으로 레이캐스트
        Ray ray = mainCamera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
        RaycastHit hit;
        bool didHit = Physics.Raycast(ray, out hit, shootRange);

        // 화면 중앙 방향으로 머즐 플래시(파티클 + 라이트) 회전
        if (muzzleFlash != null)
        {
            Vector3 aimDirection = didHit
                ? (hit.point - muzzleFlash.transform.position).normalized
                : ray.direction;

            if (aimDirection.sqrMagnitude > 0.0001f)
                muzzleFlash.transform.rotation = Quaternion.LookRotation(aimDirection);

            muzzleFlash.Clear();
            muzzleFlash.Play();
        }

        if (gunTransform != null)
            StartCoroutine(ShootRecoil());

        if (didHit)
        {
            bool isZombie = hit.collider.CompareTag("Zombie");

            // 블러드(피격) 이펙트는 좀비를 맞췄을 때만 표시
            if (isZombie && hitEffectPrefab != null)
            {
                GameObject effect = Instantiate(hitEffectPrefab, hit.point, Quaternion.LookRotation(hit.normal));
                ParticleSystem ps = effect.GetComponent<ParticleSystem>();
                if (ps != null) ps.Play();
                Destroy(effect, 2f);
            }

            if (isZombie)
            {
                Zombie zombie = hit.collider.GetComponentInParent<Zombie>();
                if (zombie != null)
                    zombie.TakeDamage(damage);
            }
        }

        OnPlayerFired?.Invoke();
    }

    IEnumerator ShootRecoil()
    {
        Vector3 recoilPos = originalGunPosition + new Vector3(0, 0.05f, -0.1f);
        Quaternion recoilRot = originalGunRotation * Quaternion.Euler(-5f, 0, 0);

        float elapsed = 0f;
        float duration = 0.05f;

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = elapsed / duration;
            gunTransform.localPosition = Vector3.Lerp(originalGunPosition, recoilPos, t);
            gunTransform.localRotation = Quaternion.Lerp(originalGunRotation, recoilRot, t);
            yield return null;
        }

        elapsed = 0f;
        while (elapsed < duration * 2f)
        {
            elapsed += Time.deltaTime;
            float t = elapsed / (duration * 2f);
            gunTransform.localPosition = Vector3.Lerp(recoilPos, originalGunPosition, t);
            gunTransform.localRotation = Quaternion.Lerp(recoilRot, originalGunRotation, t);
            yield return null;
        }

        gunTransform.localPosition = originalGunPosition;
        gunTransform.localRotation = originalGunRotation;
    }

    void StartReload()
    {
        if (currentAmmo >= maxAmmo || isReloading)
            return;

        isReloading = true;

        if (audioSource != null && reloadSound != null)
            audioSource.PlayOneShot(reloadSound);

        if (ammoUI != null)
            ammoUI.ShowReloadText();

        StartCoroutine(ReloadAnimation());
    }

    IEnumerator ReloadAnimation()
    {
        if (gunTransform == null)
        {
            yield return new WaitForSeconds(reloadTime);
            FinishReload();
            yield break;
        }

        Vector3 targetPos = originalGunPosition + magazineOutPosition;
        Quaternion targetRot = originalGunRotation * Quaternion.Euler(magazineOutRotation);
        yield return StartCoroutine(MoveGun(gunTransform.localPosition, targetPos, gunTransform.localRotation, targetRot, magazineOutTime));

        float swapElapsed = 0f;
        Vector3 swapPos = targetPos;
        while (swapElapsed < magazineSwapTime)
        {
            swapElapsed += Time.deltaTime;
            float shake = Mathf.Sin(swapElapsed * 20f) * 0.02f;
            gunTransform.localPosition = swapPos + new Vector3(shake, shake * 0.5f, 0);
            yield return null;
        }

        targetPos = originalGunPosition + magazineInPosition;
        targetRot = originalGunRotation * Quaternion.Euler(magazineInRotation);
        yield return StartCoroutine(MoveGun(gunTransform.localPosition, targetPos, gunTransform.localRotation, targetRot, magazineInTime));

        Vector3 slidePos = targetPos + slideBackPosition;
        yield return StartCoroutine(MoveGun(gunTransform.localPosition, slidePos, gunTransform.localRotation, targetRot, slideBackTime));
        yield return StartCoroutine(MoveGun(gunTransform.localPosition, targetPos, gunTransform.localRotation, targetRot, slideForwardTime));
        yield return StartCoroutine(MoveGun(gunTransform.localPosition, originalGunPosition, gunTransform.localRotation, originalGunRotation, returnTime));

        gunTransform.localPosition = originalGunPosition;
        gunTransform.localRotation = originalGunRotation;

        FinishReload();
    }

    IEnumerator MoveGun(Vector3 fromPos, Vector3 toPos, Quaternion fromRot, Quaternion toRot, float duration)
    {
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.SmoothStep(0, 1, elapsed / duration);
            gunTransform.localPosition = Vector3.Lerp(fromPos, toPos, t);
            gunTransform.localRotation = Quaternion.Lerp(fromRot, toRot, t);
            yield return null;
        }
        gunTransform.localPosition = toPos;
        gunTransform.localRotation = toRot;
    }

    void FinishReload()
    {
        currentAmmo = maxAmmo;
        isReloading = false;

        if (ammoUI != null)
        {
            ammoUI.HideReloadText();
            ammoUI.UpdateAmmoDisplay(currentAmmo, maxAmmo);
        }
    }
}