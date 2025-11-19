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
                return View();
            }

            ViewBag.MaKhoaHoc = new SelectList(_context.KHOAHOC, "MaKhoaHoc", "TenKhoaHoc");
            // không cần truyền ViewBag.MaGiangVien nữa nếu không dùng select ở view
            var model = new LOPHOC
            {
                MaGiangVien = 1 // gán mặc định 1
            };
            return View(model);
        }


        //POST: LOPHOCs/Create
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(
    [Bind("TenLopHoc,SLHocVienToiDa,NgayBatDau,NgayKetThuc,MaKhoaHoc,MaGiangVien")] LOPHOC model)
        {
            if (model.MaGiangVien == 0)
            {
                model.MaGiangVien = 1;
            }

            // --- Kiểm tra binding: nếu client để trống date thì ModelState sẽ có lỗi
            if (ModelState.ContainsKey(nameof(model.NgayBatDau)) && ModelState[nameof(model.NgayBatDau)].Errors.Count > 0)
            {
                // giữ thông điệp thân thiện
                ModelState.AddModelError(nameof(model.NgayBatDau), "❌ Ngày bắt đầu là bắt buộc.");
            }
            else
            {
                // nếu binding ok -> kiểm tra giá trị (so sánh phần Date)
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
                // nếu binding ok -> kiểm tra ngày kết thúc > ngày bắt đầu
                if (model.NgayKetThuc.Date <= model.NgayBatDau.Date)
                {
                    ModelState.AddModelError(nameof(model.NgayKetThuc), "❌ Ngày kết thúc phải sau ngày bắt đầu.");
                }
            }

            if (!ModelState.IsValid)
            {
                ViewBag.MaKhoaHoc = new SelectList(_context.KHOAHOC, "MaKhoaHoc", "TenKhoaHoc", model.MaKhoaHoc);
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
                return View(model);
            }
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
