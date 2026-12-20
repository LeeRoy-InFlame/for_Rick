using UnityEngine;

// Глаголы поворота к месту взаимодействия. Дополнение к ядру мозга.
// Разовый Face(Vector3) живёт в CharacterBrain.cs и остался как был.
public partial class CharacterBrain
{
    // Держать объект. Если на нём висит InteractionPoint — смотрим на его Look.
    // Юнит смотрит сюда каждый кадр, пока стоит. Как только пошёл — цель снимается.
    public void Face(Transform anchor)
    {
        if (self == null || self.Motor == null || anchor == null) return;

        InteractionPoint p = anchor.GetComponent<InteractionPoint>();
        self.Motor.HoldFace(p != null ? p.Look : anchor);
    }

    // Держать точку в мире.
    public void FacePoint(Vector3 point)
    {
        if (self == null || self.Motor == null) return;
        self.Motor.HoldFace(point);
    }

    // Снять удержание принудительно.
    public void ClearFace()
    {
        if (self == null || self.Motor == null) return;
        self.Motor.ClearFace();
    }
}