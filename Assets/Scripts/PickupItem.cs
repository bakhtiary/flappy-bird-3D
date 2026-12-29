using UnityEngine;

[RequireComponent(typeof(SphereCollider))]
public class PickupItem : MonoBehaviour
{
    [Header("Settings")]
    [Tooltip("Points awarded when this item is collected")]
    [SerializeField] private int points = 1;

    [Tooltip("Tag of the player object that can collect this item")]
    [SerializeField] private string playerTag = "Player";

    [Header("Rotation")]
    [Tooltip("Rotation speed in degrees per second")]
    [SerializeField] private float rotationSpeed = 90f;

    [Tooltip("Rotation axis (default: Y axis for vertical rotation)")]
    [SerializeField] private Vector3 rotationAxis = Vector3.up;

    [Header("Effects")]
    [Tooltip("Optional particle effect to play when collected")]
    [SerializeField] private ParticleSystem collectEffect;

    [Tooltip("Optional sound effect to play when collected")]
    [SerializeField] private AudioSource collectSound;

    private bool isCollected = false;

    private void Awake()
    {
        // Ensure we have a collider and it's set as a trigger
        Collider col = GetComponent<Collider>();
        if (col == null)
        {
            // If no collider exists, add a SphereCollider
            col = gameObject.AddComponent<SphereCollider>();
            Debug.Log($"Added SphereCollider to {gameObject.name}");
        }
        
        // Set collider as trigger
        col.isTrigger = true;
    }

    private void Update()
    {
        // Rotate the item around its axis
        if (!isCollected)
        {
            transform.Rotate(rotationAxis * rotationSpeed * Time.deltaTime, Space.Self);
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        // Check if the colliding object is the player
        if (!isCollected && other.CompareTag(playerTag))
        {
            CollectItem();
        }
    }

    private void CollectItem()
    {
        if (isCollected) return;

        isCollected = true;

        // Award points first because collecting the last item ends the round.
        if (GameManager.Instance != null)
        {
            GameManager.Instance.AddScore(points);
            GameManager.Instance.OnItemCollected();
        }
        else
        {
            Debug.LogWarning("GameManager instance not found! Score not added.");
        }

        // Play effects
        if (collectEffect != null)
        {
            ParticleSystem effect = Instantiate(collectEffect, transform.position, Quaternion.identity);
            effect.Play();
            
            // Destroy effect after it finishes
            Destroy(effect.gameObject, effect.main.duration + effect.main.startLifetime.constantMax);
        }

        if (collectSound != null)
        {
            collectSound.Play();
        }

        // Destroy this item
        Destroy(gameObject);
    }

    // Alternative method: can be called directly if needed
    public void Collect()
    {
        CollectItem();
    }
}

