import { browser, by, element } from 'protractor';

describe('Dashboard E2E', () => {
  beforeAll(async () => {
    await browser.get('/');
  });

  it('should display dashboard stats', async () => {
    const stats = element(by.css('.dashboard-stats'));
    expect(await stats.isPresent()).toBe(true);
  });

  it('should list recent jobs', async () => {
    const jobs = element.all(by.css('.recent-jobs .job-row'));
    expect(await jobs.count()).toBeGreaterThan(0);
  });
});

describe('Job Creation E2E', () => {
  it('should create a new job', async () => {
    await browser.get('/jobs/create');
    const topicInput = element(by.css('input[name="topic"]'));
    const submitBtn = element(by.buttonText('Create'));
    await topicInput.sendKeys('E2E Test Topic');
    await submitBtn.click();
    const jobs = element.all(by.css('.job-row'));
    expect(await jobs.count()).toBeGreaterThan(0);
  });
});
