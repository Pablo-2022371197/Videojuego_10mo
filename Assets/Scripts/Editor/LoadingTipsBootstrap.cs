#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

/// <summary>
/// Crea y registra el banco de tips de carga.
/// </summary>
[InitializeOnLoad]
public static class LoadingTipsBootstrap
{
    static LoadingTipsBootstrap()
    {
        EditorApplication.delayCall += Ensure;
        EditorApplication.playModeStateChanged += change =>
        {
            if (change == PlayModeStateChange.EnteredPlayMode
                || change == PlayModeStateChange.EnteredEditMode)
                Ensure();
        };
    }

    public static void Ensure()
    {
        var tips = AssetDatabase.LoadAssetAtPath<LoadingTips>(LoadingTips.DefaultAssetPath);
        if (tips == null)
        {
            tips = ScriptableObject.CreateInstance<LoadingTips>();
            AssetDatabase.CreateAsset(tips, LoadingTips.DefaultAssetPath);
        }

        var so = new SerializedObject(tips);
        var entries = so.FindProperty("entries");
        if (entries.arraySize < 11)
        {
            var bank = DefaultBank();
            entries.arraySize = bank.Length;
            for (var i = 0; i < bank.Length; i++)
            {
                var item = entries.GetArrayElementAtIndex(i);
                item.FindPropertyRelative("title").stringValue = bank[i].title;
                item.FindPropertyRelative("body").stringValue = bank[i].body;
            }

            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(tips);
            AssetDatabase.SaveAssets();
        }

        LoadingTips.Register(tips);
    }

    static LoadingTips.Entry[] DefaultBank()
    {
        return new[]
        {
            E("Sheol", "La Biblia hebrea llama así a la morada de los muertos, un mundo subterráneo envuelto en silencio. Allí reinan la sombra y el polvo, y el Eclesiastés lo describe vacío de obra, ciencia y sabiduría. El libro de Proverbios le atribuye un hambre propia: nunca se sacia."),
            E("Tronos", "Este coro angélico ocupa la jerarquía más alta, junto a serafines y querubines. La tradición lo entiende como el asiento desde el que Dios ejerce su juicio, firme y en orden. El arte suele pintarlo como ruedas aladas cubiertas de ojos, una imagen heredada de las visiones de Ezequiel."),
            E("Fe, esperanza y caridad", "Las tres virtudes teologales enseñan a confiar en lo invisible, aguardar lo prometido y amar con entrega. La caridad tiene el primer lugar. En el usualmente se las representa con una cruz, un ancla y un corazón. El ancla viene de la carta a los Hebreos, que habla de la esperanza como ancla del alma."),
            E("Árbol de la Vida", "El Génesis lo planta en medio del Edén como signo de una vida que perdura. Querubines y una espada encendida custodian el camino hasta él. El Apocalipsis lo muestra de nuevo, con doce frutos y hojas que sanan a las naciones. Los artistas lo han convertido en eje, en vid y en cruz que reverdece."),
            E("Querubín", "En la visión de Ezequiel lucen cuatro alas y cuatro rostros: hombre, león, buey y águila. Según el Éxodo, dos querubines de oro extendían sus alas sobre el Arca de la Alianza. Su oficio es vigilar el umbral de lo sagrado. Las alas del protagonista beben de esa estirpe de guardianes."),
            E("Hágase la luz", "El primer día del Génesis, la luz irrumpe y queda separada de las tinieblas. El sol, la luna y las estrellas aparecen después, en el cuarto día. Tres días de luz anteriores al sol: un enigma que ha intrigado a lectores durante siglos."),
            E("Esquivar", "Un toque de Shift (mando: B) te aparta de un tirón. Sin dirección, sales hacia donde mira tu personaje; con WASD, hacia donde indiques según la cámara. Aprovecha el tramo en que te desplazas, aunque el cuerpo siga inclinado un instante más. Mide el momento: con un solo toque oportuno basta."),
            E("Fijar", "Pulsa Q (mando: clic del stick derecho) para fijar al objetivo más cercano a tu alcance. Mueve la mirada para cambiar de enemigo: el cercano tiene preferencia y el lejano pide un gesto más marcado. Vuelve a pulsar la misma tecla para recuperar la cámara libre."),
            E("", ""),
            E("", ""),
            E("", ""),
        };
    }

    static LoadingTips.Entry E(string title, string body)
    {
        return new LoadingTips.Entry { title = title, body = body };
    }
}
#endif
