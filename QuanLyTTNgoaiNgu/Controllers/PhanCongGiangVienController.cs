using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using QuanLyTTNgoaiNgu.Data;
using QuanLyTTNgoaiNgu.Models;

namespace QuanLyTTNgoaiNgu.Controllers
{
    [NoCache]
    public class PhanCongGiangVienController : Controller
    {
        private readonly QuanLyTTNgoaiNguContext _context;

        public PhanCongGiangVienController(QuanLyTTNgoaiNguContext context)
        {
            _context = context;
        }

        public IActionResult Index()
        {
            return View();
        }

        public IActionResult PhanCong()
        {
            ViewData["LopHocList"] = new SelectList(_context.LOPHOC, "MaLopHoc", "TenLopHoc");
            var lichDaPhanCong = (from tkb in _context.THOIKHOABIEU
                                  join lop in _context.LOPHOC on tkb.MaLopHoc equals lop.MaLopHoc
                                  join gv in _context.GIANGVIEN on lop.MaGiangVien equals gv.MaGiangVien
                                  select new LichPhanCongItem
                                  {
                                      TenGiangVien = gv.HoTen,
                                      TenLopHoc = lop.TenLopHoc,
                                      NgayHoc = tkb.NgayHoc.Value,
                                      CaHoc = tkb.CaHoc,
                                      MaLichHoc = tkb.MaLichHoc
                                  }).OrderBy(x => x.NgayHoc).ThenBy(x => x.CaHoc).ToList();

            ViewBag.LichDaPhanCong = lichDaPhanCong;

            return View(new PhanCongGiangVienViewModel());
        }

        /// <summary>
        /// Trả về JSON: danh sách { Ngay: "yyyy-MM-dd", Cas: [ "Sáng", "Chiều", ... ] }
        /// Nếu lớp chưa có THOIKHOABIEU nào, fallback lấy từ NgayBatDau->NgayKetThuc của LOPHOC và các ca mặc định trong DB (hoặc Sáng/Chiều).
        /// </summary>
        [HttpGet]
        public IActionResult GetLichTheoLop(int maLopHoc)
        {
            var list = _context.THOIKHOABIEU
                        .Where(t => t.MaLopHoc == maLopHoc)
                        .GroupBy(t => t.NgayHoc)
                        .Select(g => new
                        {
                            Ngay = g.Key, // DateTime?
                            Cas = g.Select(x => x.CaHoc).Distinct().ToList()
                        })
                        .OrderBy(x => x.Ngay)
                        .ToList();

            if (list.Any())
            {
                var result = list.Select(x => new
                {
                    Ngay = x.Ngay.HasValue ? x.Ngay.Value.ToString("yyyy-MM-dd") : "",
                    Cas = x.Cas
                }).ToList();
                return Json(result);
            }
            else
            {
                var lop = _context.LOPHOC.Find(maLopHoc);
                if (lop == null) return Json(new List<object>());

                var allCa = _context.THOIKHOABIEU.Select(t => t.CaHoc).Distinct().ToList();
                if (!allCa.Any()) allCa = new List<string> { "Sáng", "Chiều" };

                var dates = new List<object>();
                for (var d = lop.NgayBatDau.Date; d <= lop.NgayKetThuc.Date; d = d.AddDays(1))
                {
                    dates.Add(new { Ngay = d.ToString("yyyy-MM-dd"), Cas = allCa });
                }

                return Json(dates);
            }
        }

        /// <summary>
        /// Nhận một list string JSON dạng ["yyyy-MM-dd|Ca","yyyy-MM-dd|Ca", ...]
        /// Trả về danh sách giảng viên không có xung đột với bất kỳ combo nào đã chọn.
        /// </summary>
        [HttpPost]
        public IActionResult FilterGiangVien([FromBody] List<string> selectedCombos)
        {
            if (selectedCombos == null || !selectedCombos.Any())
                return Json(new { success = false, message = "Chưa chọn ngày/ca." });

            var parsed = selectedCombos
                .Select(s =>
                {
                    var parts = s.Split('|');
                    if (parts.Length < 2) return null;
                    if (DateTime.TryParseExact(parts[0], "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var dt))
                    {
                        return new { Ngay = dt.Date, Ca = parts[1] };
                    }
                    return null;
                })
                .Where(x => x != null)
                .ToList();

            var giangViens = _context.GIANGVIEN.ToList();
            var available = new List<object>();

            foreach (var gv in giangViens)
            {
                bool conflict = false;
                foreach (var p in parsed)
                {
                    // Kiểm tra nếu giảng viên đã được gán làm giảng viên cho 1 lớp mà lớp đó có THOIKHOABIEU trùng ngày/ca
                    var exists = (from tkb in _context.THOIKHOABIEU
                                  join lop in _context.LOPHOC on tkb.MaLopHoc equals lop.MaLopHoc
                                  where tkb.NgayHoc == p.Ngay && tkb.CaHoc == p.Ca && lop.MaGiangVien == gv.MaGiangVien
                                  select tkb).Any();
                    if (exists)
                    {
                        conflict = true;
                        break;
                    }
                }
                if (!conflict)
                {
                    available.Add(new { gv.MaGiangVien, gv.HoTen, gv.ChuyenMon });
                }
            }

            return Json(new { success = true, data = available });
        }

        [HttpPost]
        public async Task<IActionResult> ThucHienPhanCong(PhanCongGiangVienViewModel model)
        {
            // 1. Khai báo biến để reuse sau này
            bool trung = false;

            // 2. Validation cơ bản
            if (model.MaGiangVienDuocChon == null
                || model.MaLopHoc == 0
                || model.NgayHoc == default
                || string.IsNullOrWhiteSpace(model.CaHoc))
            {
                ModelState.AddModelError("", "Vui lòng chọn đầy đủ Ngày, Ca học, Lớp và Giảng viên.");
            }
            else
            {
                // 3. Kiểm tra trùng lịch: có lịch nào trong THOIKHOABIEU trùng ngày/ca với giảng viên này?
                trung = (from tkb in _context.THOIKHOABIEU
                         join lopHoc in _context.LOPHOC on tkb.MaLopHoc equals lopHoc.MaLopHoc
                         where tkb.NgayHoc == model.NgayHoc
                            && tkb.CaHoc == model.CaHoc
                            && lopHoc.MaGiangVien == model.MaGiangVienDuocChon
                         select tkb).Any();

                if (trung)
                {
                    ModelState.AddModelError("", "Giảng viên này đã có lịch dạy, vui lòng chọn giảng viên khác!");
                }
                else
                {
                    // 4. Cập nhật giảng viên cho lớp
                    var lop = await _context.LOPHOC.FindAsync(model.MaLopHoc);
                    if (lop != null)
                    {
                        lop.MaGiangVien = model.MaGiangVienDuocChon.Value;
                        _context.Update(lop);
                    }

                    // 5. Tạo bản ghi lịch mới
                    var lichMoi = new THOIKHOABIEU
                    {
                        MaLopHoc = model.MaLopHoc,
                        NgayHoc = model.NgayHoc,
                        CaHoc = model.CaHoc
                    };
                    _context.THOIKHOABIEU.Add(lichMoi);

                    // 6. Lưu xuống database
                    await _context.SaveChangesAsync();

                    TempData["SuccessMessage"] = "Phân công giảng viên thành công!";
                }
            }

            // 7. Repopulate dropdown và danh sách giảng viên
            ViewData["LopHocList"] = new SelectList(
                _context.LOPHOC, "MaLopHoc", "TenLopHoc", model.MaLopHoc);
            model.DanhSachGiangVienPhuHop = _context.GIANGVIEN.ToList();

            // 8. Repopulate bảng lịch đã phân công
            ViewBag.LichDaPhanCong = (from tkb in _context.THOIKHOABIEU
                                      join lopHoc in _context.LOPHOC on tkb.MaLopHoc equals lopHoc.MaLopHoc
                                      join gv in _context.GIANGVIEN on lopHoc.MaGiangVien equals gv.MaGiangVien
                                      select new LichPhanCongItem
                                      {
                                          TenGiangVien = gv.HoTen,
                                          TenLopHoc = lopHoc.TenLopHoc,
                                          NgayHoc = tkb.NgayHoc.Value,
                                          CaHoc = tkb.CaHoc,
                                          MaLichHoc = tkb.MaLichHoc
                                      })
                                     .OrderBy(x => x.NgayHoc)
                                     .ThenBy(x => x.CaHoc)
                                     .ToList();

            // 9. Trả về View với đầy đủ model và ViewBag
            return View("PhanCong", model);
        }

        // TODO: nếu bạn có action XoaLich (bị tham chiếu ở view) thì giữ nguyên, mình không thay đổi phần đó
    }
}
