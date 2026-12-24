using System;

namespace Vtcong.Scroll
{
    // một bộ animation làm sẵn, tab Animation áp dụng bằng một lần bấm
    internal sealed class ScrollAnimStyle
    {
        public readonly string name;
        public readonly string description;
        public readonly Func<ScrollAnimSettings> create;

        // khai báo tên, mô tả và hàm tạo cấu hình mới
        internal ScrollAnimStyle(string name, string description, Func<ScrollAnimSettings> create)
        {
            this.name = name;
            this.description = description;
            this.create = create;
        }
    }

    // danh sách các bộ làm sẵn, bốn bộ đầu là bốn phương án trong bản xem trước
    internal static class ScrollAnimStyles
    {
        internal static readonly ScrollAnimStyle[] All =
        {
            new ScrollAnimStyle("Gọn", "Mờ dần và nhích lên. Kín đáo, nhẹ nhất; hợp cài đặt, hộp thư.", CreateClean),
            new ScrollAnimStyle("Nảy", "Phóng to có đà, chạy theo đường chéo. Hợp game casual, chọn màn.", CreateBouncy),
            new ScrollAnimStyle("Lướt ngang", "Trượt vào từ phải, xóa thì vuốt sang trái, hai mép mờ dần. Hợp nhiệm vụ, thông báo.", CreateSwipe),
            new ScrollAnimStyle("Chiều sâu", "Item giữa to và rõ, xa tâm nhỏ, mờ và cong nhẹ. Hợp chọn nhân vật; nên bật Snap.", CreateDepth),
            new ScrollAnimStyle("Cửa hàng", "Ô hàng bật ra lần lượt theo đường chéo, nhấn thì lún. Hợp shop dạng lưới.", CreateShop),
            new ScrollAnimStyle("Túi đồ", "Hiện nhanh từng hàng, dùng xong thì ô co lại. Hợp túi đồ có nhiều ô.", CreateBag),
            new ScrollAnimStyle("Bảng xếp hạng", "Hiện từ hạng thấp lên hạng cao, đổi hạng thì trượt êm. Hợp bảng xếp hạng.", CreateRank),
            new ScrollAnimStyle("Trò chuyện", "Mở là thấy ngay, chỉ tin nhắn mới trượt lên từ dưới. Hợp khung chat.", CreateChat),
            new ScrollAnimStyle("Album ảnh", "Ảnh thu từ lớn về vừa khung và trôi lệch nhẹ khi cuộn. Đặt ảnh trong Fx, bên dưới một mask.", CreateGallery),
            new ScrollAnimStyle("Băng chuyền", "Item hai bên nghiêng và nép vào trong. Hợp banner, chọn tướng cuộn ngang; nên bật Snap.", CreateCarousel),
            new ScrollAnimStyle("Con lăn", "Cong như bánh xe chọn số. Hợp chọn ngày giờ, số lượng; nên bật Snap.", CreateWheel),
            new ScrollAnimStyle("Lật thẻ", "Các ô lật mở ngẫu nhiên như lật bài. Hợp bộ sưu tập, quà mỗi ngày.", CreateCards),
            new ScrollAnimStyle("Thả rơi", "Item rơi xuống và nảy, xóa thì rơi khỏi danh sách. Hợp phần thưởng.", CreateDrop),
            new ScrollAnimStyle("Thạch", "Co giãn đàn hồi như thạch. Hợp game trẻ em, pet.", CreateJelly),
            new ScrollAnimStyle("Đan chéo", "Item chẵn vào từ phải, item lẻ từ trái. Hợp dòng thời gian, danh sách nhiệm vụ.", CreateZigzag),
            new ScrollAnimStyle("Gập mở", "Item mở ra và gập lại theo chiều cuộn. Hợp menu, câu hỏi thường gặp.", CreateFold),
            new ScrollAnimStyle("Thu mép", "Item nhỏ và mờ đi khi chạm mép, phần giữa giữ nguyên. Hợp danh sách dài.", CreateEdge),
            new ScrollAnimStyle("Gợn sóng", "Các item uốn lượn theo hình sóng khi cuộn. Hợp bản đồ màn chơi, đường đi.", CreateWave)
        };

        // khung chung: bật animation và đặt hiệu ứng mở, chèn, xóa
        static ScrollAnimSettings Create(ItemMotion intro, IntroOrder order, float stagger, ItemMotion insert, ItemMotion remove)
        {
            return new ScrollAnimSettings
            {
                enabled = true,
                intro = intro,
                introOrder = order,
                introStagger = stagger,
                insert = insert,
                remove = remove
            };
        }

        // Gọn
        static ScrollAnimSettings CreateClean()
        {
            return Create(
                new ItemMotion(ItemEffect.SlideUp, 0.22f, ScrollEase.OutCubic, 18f), IntroOrder.OneByOne, 0.035f,
                new ItemMotion(ItemEffect.Scale, 0.22f, ScrollEase.OutCubic, 0f),
                new ItemMotion(ItemEffect.Fade, 0.16f, ScrollEase.InCubic, 0f));
        }

        // Nảy
        static ScrollAnimSettings CreateBouncy()
        {
            ScrollAnimSettings s = Create(
                new ItemMotion(ItemEffect.Pop, 0.3f, ScrollEase.OutBack, 0f), IntroOrder.Diagonal, 0.045f,
                new ItemMotion(ItemEffect.Pop, 0.3f, ScrollEase.OutBack, 0f),
                new ItemMotion(ItemEffect.Pop, 0.2f, ScrollEase.InBack, 0f));
            s.enter = new ItemMotion(ItemEffect.Pop, 0.21f, ScrollEase.OutBack, 0f);
            s.moveDuration = 0.28f;
            s.moveEase = ScrollEase.OutBack;
            s.pressFeedback = true;
            s.pressScale = 0.9f;
            return s;
        }

        // Lướt ngang
        static ScrollAnimSettings CreateSwipe()
        {
            ScrollAnimSettings s = Create(
                new ItemMotion(ItemEffect.SlideLeft, 0.32f, ScrollEase.OutQuint, 220f), IntroOrder.OneByOne, 0.055f,
                new ItemMotion(ItemEffect.SlideLeft, 0.32f, ScrollEase.OutQuint, 220f),
                new ItemMotion(ItemEffect.SlideLeft, 0.22f, ScrollEase.InCubic, 290f));
            s.enter = new ItemMotion(ItemEffect.SlideLeft, 0.22f, ScrollEase.OutQuint, 220f);
            s.moveDuration = 0.25f;
            s.moveEase = ScrollEase.InOutCubic;
            s.position = PositionEffect.EdgeFade;
            s.positionAlpha = 0.15f;
            s.pressFeedback = true;
            s.pressScale = 0.97f;
            return s;
        }

        // Chiều sâu
        static ScrollAnimSettings CreateDepth()
        {
            ScrollAnimSettings s = Create(
                new ItemMotion(ItemEffect.Scale, 0.36f, ScrollEase.OutCubic, 0f), IntroOrder.FromCenter, 0.06f,
                new ItemMotion(ItemEffect.Fold, 0.36f, ScrollEase.OutCubic, 0f),
                new ItemMotion(ItemEffect.Fold, 0.2f, ScrollEase.InCubic, 0f));
            s.moveDuration = 0.26f;
            s.position = PositionEffect.Curve;
            s.pressFeedback = true;
            s.pressScale = 0.95f;
            return s;
        }

        // Cửa hàng
        static ScrollAnimSettings CreateShop()
        {
            ScrollAnimSettings s = Create(
                new ItemMotion(ItemEffect.Pop, 0.26f, ScrollEase.OutBack, 0f), IntroOrder.Diagonal, 0.04f,
                new ItemMotion(ItemEffect.Pop, 0.26f, ScrollEase.OutBack, 0f),
                new ItemMotion(ItemEffect.Zoom, 0.18f, ScrollEase.OutQuad, 0f));
            s.pressFeedback = true;
            s.pressScale = 0.93f;
            return s;
        }

        // Túi đồ
        static ScrollAnimSettings CreateBag()
        {
            ScrollAnimSettings s = Create(
                new ItemMotion(ItemEffect.Scale, 0.16f, ScrollEase.OutQuad, 0f), IntroOrder.LineByLine, 0.03f,
                new ItemMotion(ItemEffect.Pop, 0.2f, ScrollEase.OutBack, 0f),
                new ItemMotion(ItemEffect.Pop, 0.14f, ScrollEase.InCubic, 0f));
            s.moveDuration = 0.18f;
            s.pressFeedback = true;
            s.pressScale = 0.94f;
            return s;
        }

        // Bảng xếp hạng
        static ScrollAnimSettings CreateRank()
        {
            ScrollAnimSettings s = Create(
                new ItemMotion(ItemEffect.SlideUp, 0.3f, ScrollEase.OutQuint, 60f), IntroOrder.Reverse, 0.07f,
                new ItemMotion(ItemEffect.SlideRight, 0.3f, ScrollEase.OutQuint, 80f),
                new ItemMotion(ItemEffect.Fade, 0.16f, ScrollEase.InCubic, 0f));
            s.introMaxSteps = 10;
            s.moveDuration = 0.45f;
            s.moveEase = ScrollEase.InOutCubic;
            return s;
        }

        // Trò chuyện
        static ScrollAnimSettings CreateChat()
        {
            ScrollAnimSettings s = Create(
                new ItemMotion(ItemEffect.Fade, 0.15f, ScrollEase.OutQuad, 0f), IntroOrder.AllTogether, 0f,
                new ItemMotion(ItemEffect.SlideUp, 0.24f, ScrollEase.OutCubic, 48f),
                new ItemMotion(ItemEffect.Fold, 0.18f, ScrollEase.InCubic, 0f));
            s.moveDuration = 0.24f;
            return s;
        }

        // Album ảnh
        static ScrollAnimSettings CreateGallery()
        {
            ScrollAnimSettings s = Create(
                new ItemMotion(ItemEffect.Zoom, 0.4f, ScrollEase.OutCubic, 0f), IntroOrder.OneByOne, 0.06f,
                new ItemMotion(ItemEffect.Zoom, 0.3f, ScrollEase.OutCubic, 0f),
                new ItemMotion(ItemEffect.Scale, 0.2f, ScrollEase.InCubic, 0f));
            s.enter = new ItemMotion(ItemEffect.Fade, 0.2f, ScrollEase.OutQuad, 0f);
            s.moveDuration = 0.3f;
            s.position = PositionEffect.Parallax;
            s.positionOffset = 40f;
            return s;
        }

        // Băng chuyền
        static ScrollAnimSettings CreateCarousel()
        {
            ScrollAnimSettings s = Create(
                new ItemMotion(ItemEffect.SlideLeft, 0.4f, ScrollEase.OutCubic, 120f), IntroOrder.FromCenter, 0.08f,
                new ItemMotion(ItemEffect.Scale, 0.3f, ScrollEase.OutCubic, 0f),
                new ItemMotion(ItemEffect.SlideUp, 0.24f, ScrollEase.InCubic, 120f));
            s.moveDuration = 0.3f;
            s.position = PositionEffect.Carousel;
            s.positionScale = 0.8f;
            s.positionAlpha = 0.6f;
            s.positionOffset = 60f;
            return s;
        }

        // Con lăn
        static ScrollAnimSettings CreateWheel()
        {
            ScrollAnimSettings s = Create(
                new ItemMotion(ItemEffect.Fade, 0.25f, ScrollEase.OutCubic, 0f), IntroOrder.FromCenter, 0.03f,
                new ItemMotion(ItemEffect.Fade, 0.18f, ScrollEase.OutCubic, 0f),
                new ItemMotion(ItemEffect.Fade, 0.14f, ScrollEase.InCubic, 0f));
            s.position = PositionEffect.Wheel;
            s.positionScale = 0.85f;
            s.positionAlpha = 0.15f;
            return s;
        }

        // Lật thẻ
        static ScrollAnimSettings CreateCards()
        {
            ScrollAnimSettings s = Create(
                new ItemMotion(ItemEffect.FlipY, 0.35f, ScrollEase.OutBack, 0f), IntroOrder.Random, 0.05f,
                new ItemMotion(ItemEffect.FlipY, 0.35f, ScrollEase.OutBack, 0f),
                new ItemMotion(ItemEffect.FlipX, 0.2f, ScrollEase.InQuad, 0f));
            s.introMaxSteps = 10;
            s.pressFeedback = true;
            s.pressScale = 0.95f;
            return s;
        }

        // Thả rơi
        static ScrollAnimSettings CreateDrop()
        {
            ScrollAnimSettings s = Create(
                new ItemMotion(ItemEffect.Drop, 0.5f, ScrollEase.OutBounce, 90f), IntroOrder.Reverse, 0.06f,
                new ItemMotion(ItemEffect.Drop, 0.45f, ScrollEase.OutBounce, 70f),
                new ItemMotion(ItemEffect.Drop, 0.28f, ScrollEase.InCubic, 160f));
            s.moveDuration = 0.35f;
            s.moveEase = ScrollEase.OutBounce;
            return s;
        }

        // Thạch
        static ScrollAnimSettings CreateJelly()
        {
            ScrollAnimSettings s = Create(
                new ItemMotion(ItemEffect.Jelly, 0.6f, ScrollEase.OutElastic, 0f), IntroOrder.OneByOne, 0.05f,
                new ItemMotion(ItemEffect.Jelly, 0.6f, ScrollEase.OutElastic, 0f),
                new ItemMotion(ItemEffect.Rotate, 0.2f, ScrollEase.InBack, 0f));
            s.moveDuration = 0.4f;
            s.moveEase = ScrollEase.OutBack;
            s.pressFeedback = true;
            s.pressScale = 0.88f;
            return s;
        }

        // Đan chéo
        static ScrollAnimSettings CreateZigzag()
        {
            ScrollAnimSettings s = Create(
                new ItemMotion(ItemEffect.SlideAlternate, 0.35f, ScrollEase.OutQuint, 200f), IntroOrder.OneByOne, 0.06f,
                new ItemMotion(ItemEffect.SlideAlternate, 0.3f, ScrollEase.OutQuint, 200f),
                new ItemMotion(ItemEffect.SlideAlternate, 0.22f, ScrollEase.InCubic, 240f));
            s.enter = new ItemMotion(ItemEffect.SlideAlternate, 0.24f, ScrollEase.OutCubic, 80f);
            return s;
        }

        // Gập mở
        static ScrollAnimSettings CreateFold()
        {
            return Create(
                new ItemMotion(ItemEffect.Fold, 0.28f, ScrollEase.OutCubic, 0f), IntroOrder.OneByOne, 0.05f,
                new ItemMotion(ItemEffect.Fold, 0.28f, ScrollEase.OutCubic, 0f),
                new ItemMotion(ItemEffect.Fold, 0.2f, ScrollEase.InCubic, 0f));
        }

        // Thu mép
        static ScrollAnimSettings CreateEdge()
        {
            ScrollAnimSettings s = Create(
                new ItemMotion(ItemEffect.SlideDown, 0.25f, ScrollEase.OutCubic, 24f), IntroOrder.OneByOne, 0.035f,
                new ItemMotion(ItemEffect.Scale, 0.22f, ScrollEase.OutCubic, 0f),
                new ItemMotion(ItemEffect.Scale, 0.16f, ScrollEase.InCubic, 0f));
            s.position = PositionEffect.EdgeScale;
            s.positionScale = 0.7f;
            s.positionAlpha = 0.2f;
            return s;
        }

        // Gợn sóng
        static ScrollAnimSettings CreateWave()
        {
            ScrollAnimSettings s = Create(
                new ItemMotion(ItemEffect.Pop, 0.32f, ScrollEase.OutBack, 0f), IntroOrder.OneByOne, 0.06f,
                new ItemMotion(ItemEffect.Pop, 0.3f, ScrollEase.OutBack, 0f),
                new ItemMotion(ItemEffect.Fade, 0.18f, ScrollEase.InCubic, 0f));
            s.moveDuration = 0.3f;
            s.position = PositionEffect.Wave;
            s.positionOffset = 50f;
            s.pressFeedback = true;
            s.pressScale = 0.93f;
            return s;
        }
    }
}
