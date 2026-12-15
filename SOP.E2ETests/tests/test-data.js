module.exports = {
  administratorUser:
    process.env.E2E_USER || 'yuckzzzz89@gmail.com',
  administratorPassword:
    process.env.E2E_PASSWORD || 'Admin1234!',
  collaboratorUser:
    process.env.E2E_COLLAB_USER || 'e2e.collaborator',
  collaboratorPassword:
    process.env.E2E_COLLAB_PASSWORD || 'Collaborator1234!',
};
