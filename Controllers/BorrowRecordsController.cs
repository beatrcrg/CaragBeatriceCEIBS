using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using InventoryMvcApp.Data;
using InventoryMvcApp.Models;
namespace InventoryMvcApp.Controllers;
public class BorrowRecordsController : Controller
{
    private readonly ApplicationDbContext _context;
    public BorrowRecordsController(ApplicationDbContext context) => _context = context;

    public async Task<IActionResult> Index() =>
        View(await _context.BorrowRecords.Include(b => b.Borrower).Include(b => b.Equipment)
            .OrderByDescending(b => b.BorrowDate).ThenByDescending(b => b.Id).ToListAsync());

    public async Task<IActionResult> Create() { await Load(); return View(new BorrowRecord()); }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create([Bind("BorrowerId,EquipmentId,Quantity,BorrowDate")] BorrowRecord record)
    {
        var eq = await _context.Equipments.FindAsync(record.EquipmentId);
        if (eq == null) ModelState.AddModelError("EquipmentId", "Please select equipment.");
        else if (!eq.IsOperational) ModelState.AddModelError("EquipmentId", $"{eq.ItemName} is under repair and cannot be borrowed.");
        else if (eq.AvailableStock < record.Quantity)
            ModelState.AddModelError("Quantity", $"Insufficient stock. Only {eq.AvailableStock} unit(s) of {eq.ItemName} available.");

        if (ModelState.IsValid)
        {
            eq!.AvailableStock -= record.Quantity;
            record.IsReturned = false;
            _context.BorrowRecords.Add(record);
            await _context.SaveChangesAsync();
            return RedirectToAction(nameof(Index));
        }
        await Load(record.BorrowerId, record.EquipmentId);
        return View(record);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Return(int id)
    {
        var rec = await _context.BorrowRecords.Include(b => b.Equipment).FirstOrDefaultAsync(b => b.Id == id);
        if (rec != null && !rec.IsReturned)
        {
            rec.IsReturned = true;
            rec.Equipment!.AvailableStock += rec.Quantity;
            await _context.SaveChangesAsync();
        }
        return RedirectToAction(nameof(Index));
    }

    private async Task Load(int? borrowerId = null, int? equipmentId = null)
    {
        ViewData["BorrowerId"] = new SelectList(await _context.Borrowers.ToListAsync(), "Id", "FullName", borrowerId);
        var eqs = await _context.Equipments.Select(e => new { e.Id, Label = e.AssetTag + " - " + e.ItemName + " (Available: " + e.AvailableStock + (e.IsOperational ? ")" : ", UNDER REPAIR)") }).ToListAsync();
        ViewData["EquipmentId"] = new SelectList(eqs, "Id", "Label", equipmentId);
    }
}
