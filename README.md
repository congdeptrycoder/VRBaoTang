# Bảo Tàng Số VR (VRBaoTang)

Dự án **Bảo tàng số VR** (Bảo tàng Dân tộc học Việt Nam - Khu vực Môn - Khơ Me) phát triển trên **Unity 6 (URP)** kết hợp **XR Interaction Toolkit** và công nghệ **3D Gaussian Splatting (3DGS)** cho phép hiển thị hiện vật chụp thực tế và tương tác chi tiết theo từng bộ phận (chỉ tia hiện nút tên bộ phận, chọn làm nổi bật và xem thuyết minh).

---

## 1. Yêu cầu hệ thống & công cụ

Trước khi tải và mở dự án, máy cần cài sẵn:

1. **Unity Hub** và **Unity Editor phiên bản `6000.6.9f1`** (Unity 6).
2. **Git** (bắt buộc có trong biến môi trường `PATH` để Unity Package Manager tải được package từ GitHub).
3. **Git LFS** (bắt buộc để tải đầy đủ dữ liệu nhị phân `.ply` của mô hình 3DGS):
   * Tải tại: https://git-lfs.com/ (hoặc cài qua `winget install GitHub.GitLFS` trên Windows).

---

## 2. Hướng dẫn Clone / Pull dự án đúng cách

> **Quan trọng:** Dự án lưu các file `.ply` bằng **Git LFS**. Bạn **bắt buộc** phải cài Git LFS trước khi clone/pull, nếu không file `.ply` chỉ là file text pointer (~130 bytes) và Unity sẽ báo lỗi `Invalid PLY magic`.

```bash
# Bước 1: Kích hoạt Git LFS (chỉ cần chạy 1 lần trên máy)
git lfs install

# Bước 2: Clone dự án
git clone https://github.com/congdeptrycoder/VRBaoTang.git
cd VRBaoTang

# Bước 3: Đảm bảo toàn bộ file 3DGS (.ply) đã được tải về đầy đủ
git lfs pull
```

**Cách kiểm tra đã tải đúng file LFS:**
* Mở thư mục `Assets/StreamingAssets/3DGS/high_house/` và kiểm tra file `mai_nha.ply`.
* File hợp lệ phải có dung lượng khoảng **~80 MB** (nếu chỉ khoảng ~130 bytes là chưa chạy `git lfs pull`).

---

## 3. Cài đặt Packages & mở dự án trong Unity

1. Mở **Unity Hub** → chọn **Add → Add project from disk** → trỏ tới thư mục `VRBaoTang` vừa clone.
2. Chọn đúng phiên bản Unity **`6000.6.9f1`** để mở dự án (lần đầu mở Unity sẽ tự động import Assets và tải toàn bộ Packages, có thể mất vài phút).
3. Unity sẽ tự động cài các package chính theo `Packages/manifest.json`:
   * `com.unity.render-pipelines.universal` (`17.7.0`) — Universal Render Pipeline (URP)
   * `com.unity.xr.interaction.toolkit` (`3.6.1`) — XR Interaction Toolkit (VR)
   * `com.unity.inputsystem` (`1.20.1`) — Unity Input System
   * `com.unity.cloud.gltfast` (`6.21.0`) — glTFast
   * `org.nesnausk.gaussian-splatting` (`https://github.com/aras-p/UnityGaussianSplatting.git?path=/package`) — 3D Gaussian Splatting Renderer

### Nếu gặp lỗi tải package 3DGS thủ công
Trong trường hợp Unity không tự tải được `org.nesnausk.gaussian-splatting`:
1. Kiểm tra máy đã cài `git` và có trong `PATH` (`git --version`), sau đó khởi động lại Unity Hub & Unity Editor.
2. Vào **Window → Package Manager** → nhấn dấu **`+`** → chọn **Add package from git URL...**
3. Dán URL sau và nhấn **Add**:
   ```text
   https://github.com/aras-p/UnityGaussianSplatting.git?path=/package
   ```

### Kiểm tra cấu hình URP cho 3DGS
Dự án đã cấu hình sẵn `GaussianSplatURPFeature` trong `Assets/Settings/PC_Renderer.asset` và `Assets/Settings/Mobile_Renderer.asset`. Nếu mở trên máy mới mà không thấy hiển thị mô hình 3DGS, hãy chạy lại công cụ tự động cấu hình:
* Trên thanh menu Unity chọn: **`Tools → 3DGS → 1. Setup URP & Build All 3DGS Prefabs`**

---

## 4. Cách chạy dự án & Điều khiển

1. Mở scene **`Assets/Scenes/WelcomeScene.unity`** (màn hình chào) hoặc mở trực tiếp **`Assets/Scenes/SampleScene.unity`** (không gian bảo tàng).
2. Nhấn nút **Play** trên Unity Editor.

### Điều khiển trên Desktop (Chuột & Bàn phím)
* **`W A S D`** hoặc **Phím mũi tên**: Di chuyển trong bảo tàng.
* **Giữ Chuột phải + di chuột**: Xoay góc nhìn.
* **Di chuột vào từng bộ phận ngôi nhà 3DGS**: Hiện nút tên bộ phận ngay giữa đối tượng (ví dụ: *Mái nhà*, *Thân và cột nhà*, *Tường nhà*).
* **Click Chuột trái** (vào bộ phận hoặc trực tiếp vào nút tên): Làm nổi bật bộ phận đó (mờ các phần còn lại) và hiện bảng thuyết minh chi tiết.
* **`Esc`** hoặc bấm nút **`X`** trên bảng thuyết minh (hoặc click lại chính bộ phận đó): Bỏ chọn, trở lại trạng thái bình thường.
* **`E`** hoặc **Click Chuột trái**: Mở/đóng cửa bảo tàng và bật/tắt công tắc đèn.

### Điều khiển trên VR (XR Interaction Toolkit / XR Device Simulator)
* **Trỏ tia tay cầm** vào từng bộ phận của mô hình 3DGS để hiện nút tên bộ phận.
* Bấm **Trigger / Select** (hoặc bấm trực tiếp vào nút tên) để làm nổi bật bộ phận và xem bảng thuyết minh 3D.

---

## 5. Cách thêm mô hình 3DGS mới

1. Tạo thư mục mới trong `Assets/3DGS Model/<ten_doi_tuong>/` và copy các file `.ply` chuẩn của từng bộ phận vào đó *(lưu ý: tool sẽ tự động bỏ qua các file có đuôi `*_gg.ply`)*.
2. Trong Unity, chọn menu:
   * **`Tools → 3DGS → 1. Setup URP & Build All 3DGS Prefabs`**: Tự động đồng bộ `.ply` sạch sang `Assets/StreamingAssets/3DGS/`, cấu hình URP Feature và tạo Prefab tương tác hoàn chỉnh tại `Assets/Prefabs/3DGS/<ten_doi_tuong>.prefab`.
   * **`Tools → 3DGS → 2. Spawn All 3DGS Prefabs Into Scene`**: Đặt nhanh các Prefab 3DGS vào Scene hiện tại.
3. Chỉnh nội dung tiêu đề và mô tả cho từng bộ phận tại component **Gaussian Splat Part Interactable** trong Inspector.

---

## 6. Khắc phục lỗi thường gặp

| Lỗi | Nguyên nhân | Cách khắc phục |
| --- | --- | --- |
| `Invalid PLY magic` hoặc mô hình không load | Chưa tải dữ liệu nhị phân Git LFS (file `.ply` chỉ là pointer ~130 bytes) | Cài Git LFS, sau đó chạy `git lfs install` và `git lfs pull` trong thư mục dự án |
| Không tải được `org.nesnausk.gaussian-splatting` | Máy chưa cài Git hoặc Git chưa có trong `PATH` | Cài Git, mở lại Unity hoặc thêm thủ công qua Package Manager bằng Git URL |
| Vào Play không thấy hiển thị mô hình 3DGS | Thiếu `GaussianSplatURPFeature` trong URP Renderer | Chạy **`Tools → 3DGS → 1. Setup URP & Build All 3DGS Prefabs`** |
