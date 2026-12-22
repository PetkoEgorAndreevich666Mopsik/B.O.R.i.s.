using UnityEngine;

namespace BORis
{
    [CreateAssetMenu(menuName = "BORis/Order")]
    public sealed class OrderDefinition : ScriptableObject
    {
        public const string ZhuzhaId = "Z-001";

        [SerializeField] string orderId;
        [SerializeField] string clientName;
        [SerializeField, TextArea] string symptom;
        [SerializeField, TextArea] string personalRemark;
        [SerializeField, TextArea] string farewell;
        [SerializeField, Min(0)] int reward;
        [SerializeField] RobotRepair robotPrefab;
        [SerializeField] RobotRepair coastalRobot;
        [SerializeField] GameObject serviceModel;
        public GameObject ServiceModel => serviceModel;
        [SerializeField] bool requiresCleaning;
        [SerializeField] bool requiresSolderingStation;
        [SerializeField] bool independentDiagnosis;

        public string OrderId => orderId;
        public string ClientName => clientName;
        public string Symptom => symptom;
        public string PersonalRemark => personalRemark;
        public string Farewell => farewell;
        public int Reward => reward;
        public RobotRepair RobotPrefab => robotPrefab;
        public RobotRepair PrefabFor(bool coastal) => coastal && coastalRobot ? coastalRobot : robotPrefab;
        public bool RequiresCleaning => requiresCleaning;
        public bool RequiresSolderingStation => requiresSolderingStation;
        public bool IndependentDiagnosis => independentDiagnosis;
        public string RequirementsFor(bool coastal) => coastal && orderId == "A-001"
            ? "Очистить корпус снаружи и внутри. После сборки осмотреть плечо с корабликом."
            : coastal && orderId == "B-001"
            ? "«С чашкой я справляюсь, а сегодня уронил обед. Можно, я покажу?» Проверьте подачу обеда после ремонта."
            : Requirements;
        public string Requirements => orderId == ZhuzhaId
            ? "Устранить причину сбоя. После сборки проверить, что за Жужей не остаётся песка."
            : independentDiagnosis
            ? "Проверить работу руки, устранить причину отказа и вернуть собранного робота с успешным тестом."
            : requiresCleaning
            ? "Очистить каждый участок не менее чем на 90%.\nСобрать робота и завершить тест руки."
            : requiresSolderingStation ? "Восстановить контакт, собрать робота и завершить тест руки.\nОчистка не входит в заказ."
            : "Устранить неисправность, собрать робота и завершить тест руки.\nОчистка не входит в заказ.";

        public bool IsValid => !string.IsNullOrWhiteSpace(orderId)
            && !string.IsNullOrWhiteSpace(clientName) && !string.IsNullOrWhiteSpace(symptom)
            && reward >= 0 && robotPrefab != null && robotPrefab.gameObject.activeSelf
            && (orderId != ZhuzhaId || serviceModel != null);
    }
}
