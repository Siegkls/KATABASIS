using UnityEngine;

public interface IShotReceiver
{
    void ReceiveShot(int damage, Vector3 point, Vector3 direction);
}

[RequireComponent(typeof(BoxCollider))]
public class ShotTarget : MonoBehaviour, IShotReceiver
{
    [Min(1)] public int health = 100;
    [Min(.1f)] public float resetDelay = 1.5f;
    private int _remaining;
    private Vector3 _size;
    private float _pulse, _reset;
    private BoxCollider _box;
    private Renderer _renderer;

    private void Awake()
    {
        _remaining = health;
        _box = GetComponent<BoxCollider>();
        _renderer = GetComponent<Renderer>();
        _size = transform.localScale;
    }

    public void ReceiveShot(int damage, Vector3 point, Vector3 direction)
    {
        if (_reset > 0) return;
        _remaining -= damage;
        _pulse = .12f;
        if (_remaining > 0) return;
        _box.enabled = false;
        if (_renderer) _renderer.enabled = false;
        _reset = resetDelay;
    }

    private void Update()
    {
        if (_pulse > 0) {
            _pulse = Mathf.Max(0, _pulse - Time.deltaTime);
            transform.localScale = _size * (1f - _pulse);
        }
        if (_reset <= 0) return;
        _reset -= Time.deltaTime;
        if (_reset <= 0) {
            _remaining = health;
            _box.enabled = true;
            if (_renderer) _renderer.enabled = true;
        }
    }
}
