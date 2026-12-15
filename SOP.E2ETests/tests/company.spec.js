const { test, expect } = require('@playwright/test');
const {
  administratorPassword,
  administratorUser,
  collaboratorPassword,
  collaboratorUser,
} = require('./test-data');

let companySequence = 0;

function companyData(purpose) {
  companySequence += 1;
  const token = `${Date.now()}-${process.pid}-${companySequence}`;
  return {
    displayName: `E2E ${purpose} ${token}`,
    legalName: `PT E2E ${purpose} ${token}`,
    referenceCode: `REF-${token}`,
  };
}

async function login(page, user = administratorUser, password = administratorPassword) {
  await page.goto('/Account/Login');
  await page.getByLabel('Username atau email').fill(user);
  await page.getByLabel('Password', { exact: true }).fill(password);
  await page.getByRole('button', { name: 'Masuk ke ERP' }).click();
  await expect(page).toHaveURL(/\/$/);
}

async function createCompany(page, purpose) {
  const data = companyData(purpose);
  await page.goto('/MasterData/CreateCompany');
  await page.getByLabel('Kode Referensi').fill(data.referenceCode);
  await page.getByLabel(/Nama Legal/).fill(data.legalName);
  await page.getByLabel(/Nama Tampilan/).fill(data.displayName);
  await page.getByLabel('Bentuk Badan Usaha').selectOption('PT');
  await page.getByRole('button', { name: 'Tambah Company' }).click();

  await expect(page).toHaveURL(
    /\/MasterData\/Overview\/[0-9a-f-]+\?type=company/i,
  );
  await expect(
    page.getByRole('heading', { name: data.displayName }),
  ).toBeVisible();

  const url = new URL(page.url());
  const id = url.pathname.split('/').filter(Boolean).at(-1);
  const code = (await page.locator('.record-code').first().innerText()).trim();
  await expect(page.locator('.flash-success')).toContainText(
    `Company ${code} berhasil dibuat`,
  );
  return { ...data, code, id };
}

async function openCompanyEdit(page, company) {
  await page.goto(`/MasterData/Overview/${company.id}?type=company`);
  await page.getByRole('link', { name: 'Edit', exact: true }).click();
  await expect(page).toHaveURL(/\/Company(?:\/Index)?\?id=[0-9a-f-]+$/i);
  await expect(page.locator('[data-save-status]')).toHaveText(
    'Semua perubahan tersimpan',
  );
}

async function changeAndWaitForAutosave(page, change) {
  const form = page.locator('form[data-autosave]');
  const previousVersion = Number(await form.getAttribute('data-version'));
  await change();
  await expect
    .poll(async () => Number(await form.getAttribute('data-version')), {
      timeout: 15_000,
    })
    .toBeGreaterThan(previousVersion);
  await expect(page.locator('[data-save-status]')).toHaveText(
    'Semua perubahan tersimpan',
  );
}

async function companyRow(page, company) {
  await page.goto(
    `/MasterData/Index?type=company&search=${encodeURIComponent(company.displayName)}`,
  );
  const row = page.getByRole('row').filter({ hasText: company.displayName });
  await expect(row).toHaveCount(1);
  return row;
}

test.describe('Master Data Company', () => {
  test.beforeEach(async ({ page }) => {
    await login(page);
  });

  test('bisa membuat Company baru', async ({ page }) => {
    const company = await createCompany(page, 'Create');

    await expect(page.locator('.overview-grid')).toContainText(company.legalName);
    await expect(page.locator('.overview-grid')).toContainText(
      company.referenceCode,
    );
  });

  test('kode Company membuka halaman detail Company', async ({ page }) => {
    const company = await createCompany(page, 'Detail');
    const row = await companyRow(page, company);

    await row.getByRole('link', { name: company.code, exact: true }).click();

    await expect(page).toHaveURL(
      new RegExp(`/MasterData/Overview/${company.id}\\?type=company$`, 'i'),
    );
    await expect(
      page.getByRole('heading', { name: company.displayName }),
    ).toBeVisible();
  });

  test('bisa mengedit Company dan perubahan tersimpan', async ({ page }) => {
    const company = await createCompany(page, 'Edit');
    await openCompanyEdit(page, company);
    const editedLegalName = `${company.legalName} Diperbarui`;

    await changeAndWaitForAutosave(page, () =>
      page.getByLabel(/Nama legal/).fill(editedLegalName),
    );
    await page.goto(`/MasterData/Overview/${company.id}?type=company`);

    const legalNameField = page
      .locator('.overview-grid > div')
      .filter({ hasText: 'Nama legal' });
    await expect(legalNameField).toContainText(editedLegalName);
  });

  test('setiap field edit tersimpan dan nilai baru muncul di Audit Trail', async ({
    page,
  }) => {
    const company = await createCompany(page, 'Audit');
    await openCompanyEdit(page, company);
    const suffix = `${Date.now()}`.slice(-9);
    const values = {
      referenceCode: `AUD-${suffix}`,
      legalName: `${company.legalName} Audit`,
      displayName: `${company.displayName} Audit`,
      registrationNo: `NIB-${suffix}`,
      taxId: `991${suffix}`,
      pkpNumber: `PKP-${suffix}`,
      address: `Jl. Automation No. ${suffix.slice(-3)}`,
      phone: `+62812${suffix}`,
      email: `company.${suffix}@example.test`,
      website: `https://company-${suffix}.example.test`,
      internalNote: `Audit autosave ${suffix}`,
    };

    const changes = [
      ['referenceCode', () => page.getByLabel('Kode referensi').fill(values.referenceCode)],
      ['legalName', () => page.getByLabel(/Nama legal/).fill(values.legalName)],
      ['displayName', () => page.getByLabel(/Nama tampilan/).fill(values.displayName)],
      ['businessEntityType', () => page.getByLabel('Bentuk badan usaha').selectOption('CV')],
      ['isActive', () => page.getByLabel('Status').selectOption('false')],
      ['registrationNo', () => page.getByLabel('NIB / nomor registrasi').fill(values.registrationNo)],
      ['taxId', () => page.getByLabel('NPWP').fill(values.taxId)],
      ['pkpNumber', () => page.getByLabel('Nomor pengukuhan PKP').fill(values.pkpNumber)],
      ['isPkp', () => page.getByLabel(/Pengusaha Kena Pajak/).check()],
      ['baseCurrencyId', async () => {
        const currency = page.getByLabel('Mata uang dasar');
        const currentValue = await currency.inputValue();
        const alternatives = await currency.locator('option').evaluateAll(
          (options, selected) => options
            .filter((option) => option.value !== selected)
            .map((option) => option.value),
          currentValue,
        );
        expect(alternatives.length).toBeGreaterThan(0);
        await currency.selectOption(alternatives[0]);
      }],
      ['timezone', () => page.getByLabel('Zona waktu').selectOption('Asia/Makassar')],
      ['defaultLanguage', () => page.getByLabel('Bahasa default').selectOption('en-US')],
      ['fiscalYearStartMonth', () => page.getByLabel('Awal tahun fiskal').selectOption('4')],
      ['address', () => page.getByLabel('Alamat').fill(values.address)],
      ['phone', () => page.getByLabel('Telepon').fill(values.phone)],
      ['email', () => page.getByLabel('Email').fill(values.email)],
      ['website', () => page.getByLabel('Website').fill(values.website)],
      ['internalNote', () => page.getByLabel('Catatan internal').fill(values.internalNote)],
    ];

    for (const [, change] of changes) {
      await changeAndWaitForAutosave(page, change);
    }

    await page.reload();
    await expect(page.getByLabel('Catatan internal')).toHaveValue(
      values.internalNote,
    );
    await expect(page.getByLabel('Email')).toHaveValue(values.email);
    await expect(page.getByLabel(/Pengusaha Kena Pajak/)).toBeChecked();
    await expect(page.getByLabel('Status')).toHaveValue('false');

    const auditPanel = page.locator('#audit-trail');
    for (const [field] of changes) {
      await expect(auditPanel).toContainText(`memperbarui field ${field}`);
    }

    const latestInternalNoteAudit = auditPanel
      .locator('article')
      .filter({ hasText: 'memperbarui field internalNote' })
      .first();
    await latestInternalNoteAudit.locator('summary').click();
    await expect(latestInternalNoteAudit).toContainText(values.internalNote);
  });

  test('dua user pada mode edit saling menerima perubahan secara realtime', async ({
    browser,
    page,
  }) => {
    test.skip(
      Boolean(process.env.E2E_BASE_URL && !process.env.E2E_COLLAB_USER),
      'E2E_COLLAB_USER diperlukan untuk target UAT eksternal.',
    );
    const company = await createCompany(page, 'Realtime');
    await openCompanyEdit(page, company);

    const collaboratorContext = await browser.newContext();
    const collaboratorPage = await collaboratorContext.newPage();
    try {
      await login(collaboratorPage, collaboratorUser, collaboratorPassword);
      await collaboratorPage.goto(page.url());
      await expect(collaboratorPage.locator('[data-save-status]')).toHaveText(
        'Semua perubahan tersimpan',
      );
      await expect(page.locator('[data-presence]')).toContainText(
        `${collaboratorUser} juga membuka`,
      );

      const noteFromAdministrator = `Sync admin ${Date.now()}`;
      await changeAndWaitForAutosave(page, () =>
        page.getByLabel('Catatan internal').fill(noteFromAdministrator),
      );
      await expect(collaboratorPage.getByLabel('Catatan internal')).toHaveValue(
        noteFromAdministrator,
      );
      await page.getByRole('heading', { level: 1 }).click();

      const phoneFromCollaborator = `+62813${`${Date.now()}`.slice(-8)}`;
      await expect(collaboratorPage.getByLabel('Telepon')).toBeEnabled();
      await changeAndWaitForAutosave(collaboratorPage, () =>
        collaboratorPage.getByLabel('Telepon').fill(phoneFromCollaborator),
      );
      await expect(page.getByLabel('Telepon')).toHaveValue(
        phoneFromCollaborator,
      );
    } finally {
      await collaboratorContext.close();
    }
  });

  test('tambah Branch dari tab Company mengisi parent otomatis dan kembali ke detail', async ({
    page,
  }) => {
    const company = await createCompany(page, 'Branch');
    await page.locator('[data-tab-target="relation-branch"]').click();
    const branchPanel = page.locator('[data-tab-panel="relation-branch"]');

    await branchPanel.getByRole('link', { name: /Tambah Branch/ }).click();
    await expect(page).toHaveURL(
      new RegExp(
        `/MasterData/CreateBranch\\?parentType=company&parentId=${company.id}$`,
        'i',
      ),
    );
    await expect(page.locator('input[name="Input.CompanyId"]')).toHaveValue(
      company.id,
    );
    await expect(page.locator('.breadcrumb')).toContainText(company.code);

    const branchName = `Branch E2E ${Date.now()}`;
    const branchAddress = 'Jl. Branch Automation No. 1';
    await page.getByLabel(/Nama Branch/).fill(branchName);
    await page.getByLabel(/Alamat/).fill(branchAddress);
    await page.getByLabel('Telepon').fill('+62215550123');
    await page.getByLabel('Email').fill('branch.e2e@example.test');
    await page.getByRole('button', { name: 'Tambah Branch' }).click();

    await expect(page).toHaveURL(
      new RegExp(
        `/MasterData/Overview/${company.id}\\?type=company#relation-branch$`,
        'i',
      ),
    );
    const returnedBranchPanel = page.locator(
      '[data-tab-panel="relation-branch"]',
    );
    await expect(returnedBranchPanel).toBeVisible();
    await expect(returnedBranchPanel).toContainText(branchName);
    await expect(returnedBranchPanel).toContainText(branchAddress);

    await page.goto(
      `/MasterData/Index?type=branch&search=${encodeURIComponent(branchName)}`,
    );
    await expect(
      page.getByRole('row').filter({ hasText: branchName }),
    ).toHaveCount(1);
  });

  test('hapus Company meminta konfirmasi sebelum data dihapus', async ({ page }) => {
    const company = await createCompany(page, 'Delete');
    const row = await companyRow(page, company);
    await row.getByRole('link', { name: 'Hapus' }).click();
    await expect(page).toHaveURL(/\/RecordActions\/Delete\?/);

    let confirmationMessage = '';
    page.once('dialog', async (dialog) => {
      confirmationMessage = dialog.message();
      await dialog.dismiss();
    });
    await page.getByRole('button', { name: 'Hapus' }).click();
    await expect.poll(() => confirmationMessage).toContain(
      `Hapus Company ${company.code}`,
    );
    await expect(page).toHaveURL(/\/RecordActions\/Delete\?/);

    page.once('dialog', (dialog) => dialog.accept());
    await page.getByRole('button', { name: 'Hapus' }).click();
    await expect(page).toHaveURL(/\/MasterData\/Index\?type=company/i);
    await expect(page.locator('.flash-success')).toContainText(
      `Company ${company.code}`,
    );
    await expect(
      page.getByRole('row').filter({ hasText: company.displayName }),
    ).toHaveCount(0);
  });
});
