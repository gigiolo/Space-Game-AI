// --- File: _Scripts\Data\StoryChapterSO.cs ---
using UnityEngine;

[CreateAssetMenu(fileName = "NewStoryChapter", menuName = "Aetheris/Story Chapter")]
public class StoryChapterSO : ScriptableObject
{
    [Header("Dati Capitolo")]
    public string chapterId;
    public string chapterTitle;
    
    [TextArea(5, 15)] 
    public string chapterContent;

    [Header("Progressione")]
    [Tooltip("Indice del pianeta in cui si sblocca (0 = Terra/Iniziale, 1 = Secondo pianeta, ecc.)")]
    public int requiredPlanetIndex = 0;

    [Header("Estetica (Opzionale)")]
    public Sprite chapterIcon;
}