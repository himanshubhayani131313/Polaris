# AI use

Cursor was used to draft parts of the API, the Angular screens, and the tests. A person reviewed every change before it stayed, especially sign-in, the workflow, file checks, and notifications.

Corrections made after review:

- Visibility is limited to the CAR a person created, owns, or approves. An earlier draft let every role see every CAR.
- Demo people use `@acme.test` addresses. The shared password is in `appsettings.json` so another machine can seed users and sign in. Startup does not delete existing users or roles.
- API unit tests that return Problem Details register the MVC problem-details service. Without it, expected 400 and 401 responses threw.
- Sending a CAR back from Verification moves it to Corrective action. Changing the owner alone left the stage with the approver.
