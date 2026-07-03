using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using QuanLyTTNgoaiNgu.Data;
using QuanLyTTNgoaiNgu.Models;

namespace QuanLyTTNgoaiNgu.Controllers
{
    
    [NoCache]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public class LOPHOCsController : Controller
    {
        private readonly QuanLyTTNgoaiNguContext _context;

        public LOPHOCsController(QuanLyTTNgoaiNguContext context)
        {
            _context = context;
        }

        // GET: LOPHOCs
        public async Task<IActionResult> Index()
        {
            var list = await _context.LOPHOC
                .Include(l => l.KHOAHOC)
                .Include(l => l.GIANGVIEN)
                .ToListAsync();
            return View(list);
        }

        // GET: LOPHOCs/Create
        public IActionResult Create()
        {
            if (!_context.KHOAHOC.Any() || !_context.GIANGVIEN.Any())
            {
                ViewBag.Error = "⚠️ Vui lòng thêm dữ liệu cho bảng Khóa học và Giảng viên trước khi tạo lớp học.";
                // vẫn trả view (view sẽ hiển thị thông báo)
                ViewData["MaKhoaHoc"] = new SelectList(_context.KHOAHOC, "MaKhoaHoc", "TenKhoaHoc");
                ViewData["MaGiangVien"] = new SelectList(_context.GIANGVIEN, "MaGiangVien", "HoTen");
                return View(new LOPHOC());
            }

            ViewBag.MaKhoaHoc = new SelectList(_context.KHOAHOC, "MaKhoaHoc", "TenKhoaHoc");
            // Mặc định không ép MaGiangVien = 1 nữa — để người dùng chọn
            ViewData["MaGiangVien"] = new SelectList(_context.GIANGVIEN, "MaGiangVien", "HoTen");
            return View(new LOPHOC());
        }

        // POST: LOPHOCs/Create
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(
            [Bind("TenLopHoc,SLHocVienToiDa,NgayBatDau,NgayKetThuc,MaKhoaHoc,MaGiangVien")] LOPHOC model)
        {
            // server-side: nếu user chưa chọn giảng viên (0) -> lỗi
            if (model.MaGiangVien == 0)
            {
                ModelState.AddModelError(nameof(model.MaGiangVien), "❌ Vui lòng chọn giảng viên cho lớp học.");
            }

            // --- Kiểm tra binding: nếu client để trống date thì ModelState sẽ có lỗi
            if (ModelState.ContainsKey(nameof(model.NgayBatDau)) && ModelState[nameof(model.NgayBatDau)].Errors.Count > 0)
            {
                ModelState.AddModelError(nameof(model.NgayBatDau), "❌ Ngày bắt đầu là bắt buộc.");
            }
            else
            {
                if (model.NgayBatDau.Date < DateTime.Today)
                {
                    ModelState.AddModelError(nameof(model.NgayBatDau), "❌ Ngày bắt đầu phải từ ngày hiện tại trở đi.");
                }
            }

            if (ModelState.ContainsKey(nameof(model.NgayKetThuc)) && ModelState[nameof(model.NgayKetThuc)].Errors.Count > 0)
            {
                ModelState.AddModelError(nameof(model.NgayKetThuc), "❌ Ngày kết thúc là bắt buộc.");
            }
            else
            {
                if (model.NgayKetThuc.Date <= model.NgayBatDau.Date)
                {
                    ModelState.AddModelError(nameof(model.NgayKetThuc), "❌ Ngày kết thúc phải sau ngày bắt đầu.");
                }
            }

            // Nếu các validation ngày ok và user đã chọn giảng viên -> kiểm tra giảng viên có rảnh không
            if (!ModelState.IsValid)
            {
                ViewBag.MaKhoaHoc = new SelectList(_context.KHOAHOC, "MaKhoaHoc", "TenKhoaHoc", model.MaKhoaHoc);
                ViewData["MaGiangVien"] = new SelectList(_context.GIANGVIEN, "MaGiangVien", "HoTen", model.MaGiangVien);
                return View(model);
            }

            // Server-side kiểm tra trùng lịch (nếu giảng viên đã có lớp overlap với khoảng thời gian mới thì báo lỗi)
            var conflict = await _context.LOPHOC.AnyAsync(l =>
                l.MaGiangVien == model.MaGiangVien
                && l.NgayBatDau <= model.NgayKetThuc
                && l.NgayKetThuc >= model.NgayBatDau
            );

            if (conflict)
            {
                ModelState.AddModelError(nameof(model.MaGiangVien), "❌ Giảng viên này đã bận trong khoảng thời gian đã chọn. Vui lòng chọn giảng viên khác.");
                ViewBag.MaKhoaHoc = new SelectList(_context.KHOAHOC, "MaKhoaHoc", "TenKhoaHoc", model.MaKhoaHoc);
                ViewData["MaGiangVien"] = new SelectList(_context.GIANGVIEN, "MaGiangVien", "HoTen", model.MaGiangVien);
                return View(model);
            }

            try
            {
                _context.Add(model);
                await _context.SaveChangesAsync();
                return RedirectToAction("Create", "THOIKHOABIEUx", new { maLopHoc = model.MaLopHoc });
            }
            catch (Exception ex)
            {
                ModelState.AddModelError("", "❌ Lỗi lưu dữ liệu: " + ex.Message);
                ViewBag.MaKhoaHoc = new SelectList(_context.KHOAHOC, "MaKhoaHoc", "TenKhoaHoc", model.MaKhoaHoc);
                ViewData["MaGiangVien"] = new SelectList(_context.GIANGVIEN, "MaGiangVien", "HoTen", model.MaGiangVien);
                return View(model);
            }
        }

        // New: API endpoint để trả về danh sách giảng viên "rảnh" trong khoảng start..end
        // gọi bằng GET: /LOPHOCs/AvailableGiangVien?start=2025-11-25&end=2025-12-01
        [HttpGet]
        public async Task<JsonResult> AvailableGiangVien(string start, string end)
        {
            if (!DateTime.TryParse(start, out var s) || !DateTime.TryParse(end, out var e))
            {
                return Json(new { success = false, message = "Ngày không hợp lệ." });
            }

            if (s.Date > e.Date)
            {
                return Json(new { success = false, message = "Ngày bắt đầu phải trước hoặc bằng ngày kết thúc." });
            }

            // Tìm giảng viên đang bận (có lớp overlap)
            var busyGiangVienIds = await _context.LOPHOC
                .Where(l => l.NgayBatDau <= e && l.NgayKetThuc >= s)
                .Select(l => l.MaGiangVien)
                .Distinct()
                .ToListAsync();

            var available = await _context.GIANGVIEN
                .Where(g => !busyGiangVienIds.Contains(g.MaGiangVien))
                .Select(g => new { id = g.MaGiangVien, text = g.HoTen })
                .ToListAsync();

            return Json(new { success = true, items = available });
        }


        // GET: LOPHOCs/Edit/5
        public async Task<IActionResult> Edit(int? id)
        {
            if (id == null) return NotFound();
            var lop = await _context.LOPHOC.FindAsync(id);
            if (lop == null) return NotFound();

            ViewData["MaKhoaHoc"] = new SelectList(_context.KHOAHOC, "MaKhoaHoc", "TenKhoaHoc", lop.MaKhoaHoc);
            ViewData["MaGiangVien"] = new SelectList(_context.GIANGVIEN, "MaGiangVien", "HoTen", lop.MaGiangVien);
            return View(lop);
        }

        // POST: LOPHOCs/Edit/5
        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id,
            [Bind("MaLopHoc,TenLopHoc,SLHocVienToiDa,NgayBatDau,NgayKetThuc,MaKhoaHoc,MaGiangVien")] LOPHOC model)
        {
            if (id != model.MaLopHoc) return NotFound();

            if (ModelState.IsValid)
            {
                _context.Update(model);
                await _context.SaveChangesAsync();
                return RedirectToAction(nameof(Index));
            }

            ViewData["MaKhoaHoc"] = new SelectList(_context.KHOAHOC, "MaKhoaHoc", "TenKhoaHoc", model.MaKhoaHoc);
            ViewData["MaGiangVien"] = new SelectList(_context.GIANGVIEN, "MaGiangVien", "HoTen", model.MaGiangVien);
            return View(model);
        }

        // GET: LOPHOCs/Details/5
        public async Task<IActionResult> Details(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var lOPHOC = await _context.LOPHOC
                .Include(l => l.GIANGVIEN)
                .Include(l => l.KHOAHOC)
                .FirstOrDefaultAsync(m => m.MaLopHoc == id);
            if (lOPHOC == null)
            {
                return NotFound();
            }

            return View(lOPHOC);
        }

        // GET: LOPHOCs/Delete/5
        public async Task<IActionResult> Delete(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var lOPHOC = await _context.LOPHOC
                .Include(l => l.GIANGVIEN)
                .Include(l => l.KHOAHOC)
                .FirstOrDefaultAsync(m => m.MaLopHoc == id);
            if (lOPHOC == null)
            {
                return NotFound();
            }

            return View(lOPHOC);
        }

        // POST: LOPHOCs/Delete/5
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(int id)
        {
            // Lấy lớp để trả view nếu cần
            var lop = await _context.LOPHOC
                        .Include(l => l.GIANGVIEN)
                        .Include(l => l.KHOAHOC)
                        .FirstOrDefaultAsync(l => l.MaLopHoc == id);

            if (lop == null)
            {
                return NotFound();
            }

            // Kiểm tra xem có học sinh (PHIEUDANGKY) đăng ký lớp này không
            var hasRegistrations = await _context.PHIEUDANGKY.AnyAsync(p => p.MaLopHoc == id);
            if (hasRegistrations)
            {
                // Trả về view Delete cùng thông báo thân thiện
                ViewBag.Error = "Không thể xóa lớp này vì đã có học sinh đăng ký.";
                return View("Delete", lop);
            }

            try
            {
                _context.LOPHOC.Remove(lop);
                await _context.SaveChangesAsync();
                return RedirectToAction(nameof(Index));
            }
            catch (DbUpdateException)
            {
                // Phòng trường hợp có FK khác hoặc lỗi DB bất ngờ: cũng hiển thị thông báo thân thiện
                ViewBag.Error = "Không thể xóa lớp này vì đã có dữ liệu liên quan (ví dụ: học sinh đăng ký).";
                return View("Delete", lop);
            }
        }


        private bool LOPHOCExists(int id)
        {
            return _context.LOPHOC.Any(e => e.MaLopHoc == id);
        }
    }
}
