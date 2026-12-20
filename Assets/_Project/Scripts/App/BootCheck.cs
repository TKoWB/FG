using System.IO;
using UnityEngine;
using FG.Sim; // dùng được vì FG.App có tham chiếu FG.Sim

namespace FG.App
{
    /// <summary>
    /// Script kiểm tra tạm thời: assembly nối đúng và hai thư mục chứa pack tồn tại.
    /// Sẽ xóa khi có bootstrap thật.
    /// </summary>
    public class BootCheck : MonoBehaviour
    {
        private void Start()
        {
            Debug.Log($"[BootCheck] {SimInfo.AssemblyName} sẵn sàng, {SimInfo.TicksPerSecond} tick/giây");

            // Pack có sẵn đi kèm game
            string builtIn = Path.Combine(Application.streamingAssetsPath, "Characters");

            // Pack do người chơi/cộng đồng tự thả vào (không cần Unity)
            string user = Path.Combine(Application.persistentDataPath, "Characters");
            Directory.CreateDirectory(user);

            Debug.Log($"[BootCheck] Pack có sẵn: {builtIn} (tồn tại: {Directory.Exists(builtIn)})");
            Debug.Log($"[BootCheck] Pack người dùng: {user} (tồn tại: {Directory.Exists(user)})");
        }
    }
}