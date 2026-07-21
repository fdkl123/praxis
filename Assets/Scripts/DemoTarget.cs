using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// A sample component to poke at from the Praxis console. Try, in the in-game console
/// or via `praxis eval`:
///   var d = UnityEngine.Object.FindObjectOfType&lt;DemoTarget&gt;();
///   d.health = 100;
///   d.items.Add("sword");
///   d.SpinSpeed *= 2;
/// </summary>
public sealed class DemoTarget : MonoBehaviour
{
    [Header("Poke these from the Praxis console")]
    public int health = 42;
    public string playerName = "Hero";
    public float SpinSpeed = 30f;
    public List<string> items = new List<string> { "torch", "map" };

    public int TakeDamage(int amount)
    {
        health = Mathf.Max(0, health - amount);
        return health;
    }

    private void Update()
    {
        transform.Rotate(Vector3.up, SpinSpeed * Time.deltaTime);
    }
}
