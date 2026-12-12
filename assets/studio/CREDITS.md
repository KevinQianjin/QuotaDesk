# 工作室美術來源

QuotaDesk 的 Windows 程式碼採 MIT 授權。2.28.0 版的角色、動作與家具由本專案的 `StudioPeople.cs`、`StudioFloor.cs` 及 `StudioFurniture.cs` 等程式在本機建立。窗外的山湖景觀 `Alpine.png` 使用 OpenAI 圖像生成工具為本專案製作，隨執行檔內嵌。日間、黃昏和夜間色調由程式處理。

## 2.27.0 歷史素材

以下角色、動作與家具由原作者以 CC0 1.0 釋出。原發行包的授權說明附在同一資料夾。[CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/)

| 作品 | 作者 | 使用內容 |
| --- | --- | --- |
| [KayKit Adventurers](https://github.com/KayKit-Game-Assets/KayKit-Character-Pack-Adventures-1.0/tree/672074b73ba276876a19e8816ecdc5241817ab47) | Kay Lousberg | Mage、Knight、Rogue、Barbarian、Rogue Hooded，原有貼圖與坐姿、起身、行走動畫 |
| [KayKit Furniture Bits](https://github.com/KayKit-Game-Assets/KayKit-Furniture-Bits-1.0/tree/96d5930a8dbdb363409bbc2d3341718b00e17c9c) | Kay Lousberg | 木椅、書桌、桌燈、置物架與邊櫃 |
| [Robot Expressive](https://github.com/mrdoob/three.js/tree/3e63be6d50314a564aee30b1639f42138bc01466/examples/models/gltf/RobotExpressive) | Tomás Laulhé（Quaternius），Don McCurdy 修改 | 機器人網格、材質與動作 |

2.27.0 版工作室曾載入隨程式發行的三維網格。打字、托腮、讀稿與交付文件使用原角色骨架重新擺姿，一般成員的衣著、五官與配色取自原作。主管沿用 Robot Expressive 的骨架，另製白金配色、隊長帽、帽徽與胸章。

## 重新產生舊版模型

2.28.0 的建置已停用本目錄的 .studio 檔案。若要重新轉檔，從上表固定版本下載 Adventurers 的五個同名 GLB、RobotExpressive.glb，以及 Furniture Bits 的 chair_A_wood、lamp_table、table_medium、shelf_B_large_decorated、cabinet_medium_decorated 的 glTF、配套 .bin 與 furniturebits_texture.png。將它們放在同一資料夾，在已安裝 NumPy、SciPy 與 Pillow 的 Python 環境執行下列指令。

```
python tools/bake_studio.py <原始模型資料夾> assets/studio
```
