local abManager = CS.AssetBundleManager.Instance

abManager:LoadPrefabAsync("cube", "Cube", function(prefab)
    if prefab then
        local go = CS.UnityEngine.GameObject.Instantiate(prefab)
        local rb = go:GetComponent(typeof(CS.UnityEngine.Rigidbody))
        rb:AddForce(CS.UnityEngine.Vector3.right * 1, CS.UnityEngine.ForceMode.Impulse)
    end
end)
