using ClinicSystem.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ClinicSystem.Controllers
{
    [Authorize(Roles = "Admin")]
    public class DoctorsController : Controller
    {
        private readonly ClinicStore _store;

        public DoctorsController(ClinicStore store)
        {
            _store = store;
        }

        // READ (list) - implemented
        public IActionResult Index() => View(_store.GetDoctors());

        // TODO: Details(int? id)            - show doctor profile + upcoming appointments
        // TODO: Create() GET / POST         - add doctor (add AddDoctor to ClinicStore)
        // TODO: Edit(int? id) GET / POST    - update doctor
        // TODO: Delete(int? id) GET / POST  - delete doctor (block if appointments exist, like PatientsController)
    }
}
