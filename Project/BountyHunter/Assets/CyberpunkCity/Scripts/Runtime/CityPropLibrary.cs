using UnityEngine;

namespace CyberpunkCity
{
    /// <summary>
    /// Realistic CC0 assets (ambientCG PBR materials, Poly Haven models) imported by
    /// Tools > Cyberpunk City > Import Realistic Assets. Every field is optional: the generator falls back to its
    /// procedural materials/geometry when one is missing.
    /// </summary>
    [CreateAssetMenu(menuName = "Cyberpunk City/Prop Library", fileName = "CityPropLibrary")]
    public class CityPropLibrary : ScriptableObject
    {
        [Header("PBR materials (1 texture tile = tileSize metres)")]
        public Material asphalt;
        public Material pavers;
        public Material concreteSmooth;
        public Material concreteDark;
        public Material gravel;
        public Material metalPanels;
        public Material blackMetal;
        public Material corrugated;
        public Material tilesDark;
        public Material tilesBath;
        public Material woodFloor;
        public Material plasterWhite;
        public Material plasterOld;
        public Material leather;
        public Material carpet;
        public Material rug;
        public Material rubber;
        public Material diamondPlate;
        public Material rustyMetal;
        public Material chrome;
        public Material brushedSteel;
        public Material paintWhite;
        public Material paintYellow;
        public Material windowGlass;
        public Material ceramic;
        public Material ceilingPaint;
        public Material mirror;
        public Material marble;
        public Material tilesWhite;
        public Material tilesTerrazzo;
        public Material upholstery;
        public Material lightWood;

        [Header("Facade cladding (HD city)")]
        [Tooltip("Red city brick (punched-window blocks).")]
        public Material brickRed;
        [Tooltip("Pale modern brick.")]
        public Material brickPale;
        [Tooltip("Dark glazed brick (slit-window blocks).")]
        public Material brickDark;
        [Tooltip("Board-formed concrete (ribbon-window blocks).")]
        public Material concreteBoard;
        [Tooltip("Smooth precast concrete.")]
        public Material concretePrecast;
        [Tooltip("Large square sidewalk slabs.")]
        public Material paversSlab;

        [Header("Textiles (Tools ▸ Cyberpunk City ▸ Add Surface Textures)")]
        [Tooltip("Woven cotton for sheets, pillows, towels and bath mats.")]
        public Material linen;
        [Tooltip("Heavier linen for curtains.")]
        public Material curtain;
        [Tooltip("Woven throw / duvet cover.")]
        public Material blanket;

        [Header("Interior models")]
        public GameObject armchair;
        public GameObject coffeeTable;
        public GameObject sideTable;
        public GameObject shelves;
        public GameObject plantSmall;
        public GameObject plantLarge;
        public GameObject deskLamp;
        public GameObject ceilingFan;
        public GameObject bedFrame;
        public GameObject barStool;
        public GameObject stove;
        public GameObject laptop;
        public GameObject gameConsole;
        public GameObject boombox;
        public GameObject wallClock;
        public GameObject ottoman;
        public GameObject hangingLamp;
        public GameObject fluorescentLight;
        public GameObject securityCamera;
        public GameObject throwPillows;
        public GameObject sideboard;
        public GameObject dresser;
        public GameObject nightstand;
        public GameObject pictureFrame1;
        public GameObject pictureFrame2;
        public GameObject standingFrame;
        public GameObject pendantLamp;
        public GameObject bookshelf;
        public GameObject books;
        public GameObject trashBag;

        [Header("Street models")]
        public GameObject trashCan;
        public GameObject utilityBox1;
        public GameObject utilityBox2;
        public GameObject manhole;
        public GameObject acUnit;
        public GameObject rollerShutterDoor;
        public GameObject rollerShutterWindow;
        public GameObject barrelStove;
        public GameObject securityLight;
        public GameObject barrel;
        public GameObject streetSeating;
        public GameObject tyre;
        public GameObject coveredCar;
        public GameObject hydrant;
        public GameObject streetLamp;

        public bool HasMaterials => asphalt != null && pavers != null && concreteSmooth != null;
    }
}
