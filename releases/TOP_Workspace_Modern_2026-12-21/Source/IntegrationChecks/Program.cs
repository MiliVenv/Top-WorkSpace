using System.Data;
using Delta.Workspace.Data;
using Delta.Workspace.Models;
var temp=Path.Combine(Path.GetTempPath(),"delta-check-"+Guid.NewGuid());Environment.SetEnvironmentVariable("DELTA_DATA_DIR",temp);
void Check(bool ok,string name){if(!ok)throw new Exception(name);Console.WriteLine("PASS "+name);}
var db=new SqlBacklogStore();Check(db.Projects.Count==1,"seed project");Check(db.List(1).Count==3,"seed backlog");
var draft=new BacklogItem(0,1,null,"Проверка сохранения",null,"Готово","Task","Medium",2,"Ready",4,1,DateTime.Now);
int item=db.Save(draft);Check(item>3,"create backlog item");
int sprint=db.Action("Create",1,name:"Тестовый спринт",goal:"Проверить работу",start:DateTime.Today,end:DateTime.Today.AddDays(7));
Check(sprint>0,"create sprint");db.Action("Add",1,sprint,item);Check(db.Read("SELECT StoryPointsAtPlanning FROM SprintBacklogItems WHERE SprintId=@s",("@s",sprint)).Rows[0].Field<int>(0)==2,"SP snapshot");
var reopened=new SqlBacklogStore();Check(reopened.List(1).Any(x=>x.Id==item),"persist after reopen");
reopened.Action("Start",1,sprint);int placement=(int)reopened.Read("SELECT Id FROM SprintBacklogItems WHERE BacklogItemId=@id AND IsCurrentPlacement=1",("@id",item)).Rows[0][0];
reopened.Execute("UpdateSprintItem",("@id",placement),("@u",1),("@st","выполнен"));Check(reopened.List(1).Single(x=>x.Id==item).Status=="Done","complete task");
reopened.Execute("CompleteAndCarryOver",("@s",sprint),("@u",1),("@target",null));Check(reopened.Read("SELECT CompletedStoryPoints FROM SprintSummaries WHERE SprintId=@s",("@s",sprint)).Rows[0].Field<int>(0)==2,"sprint summary");
Console.WriteLine("Checks done");
int second=reopened.Action("Create",1,name:"Незавершённый",goal:"Проверить перенос",start:DateTime.Today.AddDays(8),end:DateTime.Today.AddDays(14));
int target=reopened.Action("Create",1,name:"Следующий",goal:"Продолжить",start:DateTime.Today.AddDays(15),end:DateTime.Today.AddDays(21));
reopened.Action("Add",1,second,1);reopened.Action("Start",1,second);
reopened.Execute("CompleteAndCarryOver",("@s",second),("@u",1),("@target",target));
Check(reopened.Read("SELECT count(*) C FROM SprintBacklogItems WHERE SprintId=@s AND BacklogItemId=1 AND IsCurrentPlacement=1",("@s",target)).Rows[0].Field<int>(0)==1,"carry unfinished task");
Check(reopened.Read("SELECT CarriedOverItemsCount FROM SprintSummaries WHERE SprintId=@s",("@s",second)).Rows[0].Field<int>(0)==1,"carry count in summary");

using var kanbanDb=new Top.Workspace.Core.Data.DatabaseConnection(Path.Combine(temp,"data.db"));
kanbanDb.Open();Top.Workspace.Core.Data.DatabaseInitializer.Initialize(kanbanDb);
using var kanban=new Top.Workspace.Core.Services.TaskService(kanbanDb);
var all=await kanban.GetAllTasksAsync(1);
Console.WriteLine("Kanban initialized, tasks: "+all.Count);
int kanbanId=await kanban.CreateTaskAsync(new Top.Workspace.Core.Models.TaskDto {ProjectId=1,BoardColumnId=1,StatusId=1,ReporterId=1,Title="Тест Канбан",Priority="medium"},1);
Check(kanbanId>0,"create Kanban task");
Check((await kanban.GetAllTasksAsync(1)).Any(x=>x.Id==kanbanId),"read Kanban task");
Check(await kanban.MoveTaskToColumnAsync(kanbanId,2,2,1),"move Kanban task");
Check(reopened.List(1).Any(x=>x.Id==item),"Delta data preserved after Kanban");
Check(reopened.Read("SELECT count(*) FROM BacklogItems WHERE TaskId=@id",("@id",kanbanId)).Rows[0].Field<int>(0)==1,"Kanban task linked to backlog");
reopened.SyncExistingTasks();
Check(reopened.Read("SELECT count(*) FROM BacklogItems WHERE TaskId IS NULL AND IsArchived=0").Rows[0].Field<int>(0)==0,"existing backlog linked to Kanban");
var linkedDraft=new BacklogItem(0,1,null,"Связанный элемент",null,null,"Task","Low",null,"New",20,1,DateTime.UtcNow);
int linkedId=reopened.Save(linkedDraft);
int linkedTask=(int)reopened.Read("SELECT TaskId FROM BacklogItems WHERE Id=@id",("@id",linkedId)).Rows[0][0];
Check((await kanban.GetAllTasksAsync(1)).Any(x=>x.Id==linkedTask),"new backlog item visible on Kanban");
reopened.Archive(1,linkedId);
Check(!reopened.List(1).Any(x=>x.Id==linkedId) && !(await kanban.GetAllTasksAsync(1)).Any(x=>x.Id==linkedTask),"backlog archive preserves hidden linked task");
Check(await kanban.DeleteTaskAsync(kanbanId,1),"Kanban archive action");
Check(!reopened.List(1).Any(x=>x.TaskId==kanbanId),"Kanban archive hides linked backlog item");
int activeSprint=reopened.Action("Create",1,name:"Синхронизация",goal:"Проверить Канбан",start:DateTime.Today.AddDays(22),end:DateTime.Today.AddDays(29));
int readyItem=2;
reopened.Action("Add",1,activeSprint,readyItem);
reopened.Action("Start",1,activeSprint);
int readyTask=(int)reopened.Read("SELECT TaskId FROM BacklogItems WHERE Id=@id",("@id",readyItem)).Rows[0][0];
Check(await kanban.MoveTaskToColumnAsync(readyTask,2,2,1),"move linked active sprint task");
Check(reopened.Read("SELECT BoardStatus FROM SprintBacklogItems WHERE SprintId=@id AND BacklogItemId=@item",("@id",activeSprint),("@item",readyItem)).Rows[0].Field<string>(0)=="в работе","Kanban movement reflected in Scrum");
try { await kanban.DeleteTaskAsync(readyTask,1); throw new Exception("archive active task must fail"); }
catch(InvalidOperationException) { Console.WriteLine("PASS active sprint task protected from archive"); }
try { await kanban.MoveTaskToColumnAsync(readyTask,3,3,99); throw new Exception("unauthorized move must fail"); }
catch(InvalidOperationException) { Console.WriteLine("PASS unauthorized movement rejected"); }
var bootstrapDir=Path.Combine(Path.GetTempPath(),"delta-bootstrap-"+Guid.NewGuid());
Environment.SetEnvironmentVariable("DELTA_DATA_DIR",bootstrapDir);
var bootstrapStore=new SqlBacklogStore();
using(var bootstrapDb=new Top.Workspace.Core.Data.DatabaseConnection(bootstrapStore.DatabasePath))
{
 bootstrapDb.Open();Top.Workspace.Core.Data.DatabaseInitializer.Initialize(bootstrapDb);
 bootstrapStore.SyncExistingTasks();bootstrapStore.SyncExistingTasks();
 using var bootstrapService=new Top.Workspace.Core.Services.TaskService(bootstrapDb);
 Check((await bootstrapService.GetAllTasksAsync(1)).Count==bootstrapStore.List(1).Count,"startup migration links each backlog item once");
}
