"""Small static guard complementing, not replacing, native menu test/runtime counters."""
from pathlib import Path
import unittest
BASE=Path(__file__).resolve().parents[3]
class MenuSource(unittest.TestCase):
    def test_presentation_dependencies(self):
        for file in ("MenuArtwork.cs","MenuDemo/IslandGeometry.cs","MenuDemo/PorchGarden.cs"):
            text=(BASE/"src/UI"/file).read_text()
            for absent in ("Image.LoadFromFile","res://assets/branding","res://assets/menu-island","IInferenceProvider","HttpClient","SimulationWorld","WorldLibrary","VocalLanguage(","File.Write","OS.Execute"):
                self.assertNotIn(absent,text,(file,absent))
    def test_proof_is_not_in_main_scene(self):
        scene=(BASE/"Main.tscn").read_text()
        self.assertNotIn("PorchProofObserver",scene)
        self.assertNotIn("pixel-menu-proof",scene)
    def test_seven_navigation_actions_remain(self):
        hub=(BASE/"src/UI/SaveHub.cs").read_text()
        for caption in ("New World","Continue","Load Save","Model Setups","Capacity lab","Settings","Exit"):
            self.assertIn('Nav("'+caption+'"',hub)
