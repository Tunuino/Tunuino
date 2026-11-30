#include "../ui/WriteButtonState.h"
#include "ParameterWidget.h"
#include "../protocol/VtecCodec.h"
#include "../protocol/Vvt2Codec.h"
#include "../protocol/EtbCodec.h"
#include "../ui/CalibrationAppearance.h"
#include <QVBoxLayout>
#include <QToolBar>
#include <QTableWidget>
#include <QHeaderView>
#include <QComboBox>
#include <QCheckBox>
#include <QDoubleSpinBox>
#include <QLabel>
#include <QPushButton>
#include <QStyle>
#include <QMessageBox>
#include <QFileDialog>
#include <QFile>
#include <QSaveFile>
#include <QJsonDocument>
#include <QJsonObject>
#include <QCryptographicHash>
#include <algorithm>
#include <QInputDialog>
#include <QSignalBlocker>
#include <QEvent>
#include <QGroupBox>
#include <QScrollArea>
#include <QFormLayout>
#include <QToolButton>
#include <QAction>
#include <QTimer>
#include <QSet>
#include <QStandardItemModel>
#include "../calibration/SensorUi.h"
#include "../protocol/VssCodec.h"
#include "../protocol/Cam2Codec.h"
#include <cmath>
namespace tunuino {
namespace {bool connectorField(const ParameterBlock &b,const ParameterField &f){return b.key.endsWith(".outputs")||f.key=="input"||b.key=="inputs.pressure"||((b.key=="vtec.setup"||b.key=="vvt.parameters"||b.key=="vvt.cam2.parameters")&&f.key=="output");}bool pulseBlock(const QString &key){return key=="inputs.vss"||key=="speed.vehicle"||key=="inputs.cam2";}bool digitalInput(const QString &key){return key=="inputs.primary"||key=="inputs.cam1";}}
ParameterWidget::ParameterWidget(ParameterBlock block,QWidget *parent):QWidget(parent),block_(std::move(block)){
    setObjectName(block_.key);auto *layout=new QVBoxLayout(this);layout->setContentsMargins(4,4,4,4);layout->setSpacing(3);
    auto *toolbar=new QToolBar(this);toolbar->setObjectName("parameterToolbar");toolbar->setIconSize(QSize(24,24));
    auto *open=toolbar->addAction(CalibrationAppearance::icon(CalibrationAppearance::Open),tr("Open parameters"));auto *store=toolbar->addAction(CalibrationAppearance::icon(CalibrationAppearance::Save),tr("Save parameters"));auto *reset=toolbar->addAction(CalibrationAppearance::icon(CalibrationAppearance::Defaults),tr("Restore to defaults"));auto *help=toolbar->addAction(CalibrationAppearance::icon(CalibrationAppearance::Help),tr("Help"));toolbar->insertSeparator(help);toolbar->setStyleSheet("QToolBar{background:#1d2022;border:1px solid #a0a19a;padding:1px;spacing:2px;}QToolButton{padding:1px;border:0;min-width:26px;min-height:26px;}QToolButton:hover{background:#0078d7;}");layout->addWidget(toolbar);
    auto *section=new QLabel(block_.title.section(" - ",-1),this);section->setObjectName("parameterSection");if((block_.key=="vvt.parameters"||block_.key=="vvt.cam2.parameters"))section->setText(tr("Parameters"));if((block_.key=="vvt.pid"||block_.key=="vvt.cam2.pid"))section->setText(tr("PID"));section->setStyleSheet("background:#666764;color:#f0f0e8;font-size:10pt;font-weight:600;padding:3px;border:1px solid #a4a59b;");layout->addWidget(section);
    connect(open,&QAction::triggered,this,[this]{file(false);});connect(store,&QAction::triggered,this,[this]{file(true);});connect(reset,&QAction::triggered,this,[this]{defaults();});connect(help,&QAction::triggered,this,[this]{QMessageBox::information(this,block_.title,block_.help);});
    if((block_.key=="vvt.parameters"||block_.key=="vvt.cam2.parameters")){auto *capture=new QAction(CalibrationAppearance::icon(CalibrationAppearance::Wizard),(block_.page==9?tr("Copy current CAM 2 edge as reference"):tr("Copy current CAM 1 edge as reference")),this);capture->setObjectName("vvtCaptureReference");connect(capture,&QAction::triggered,this,[this]{if(captureCamReference)captureCamReference();});}
    if(block_.page==12&&(block_.key=="etb.pedal"||block_.key.endsWith(".sensors"))){for(bool full:{false,true}){auto *capture=toolbar->addAction(CalibrationAppearance::icon(CalibrationAppearance::Wizard),full?tr("Copy current voltages as 100% reference"):tr("Copy current voltages as 0% reference"));capture->setObjectName(full?"etbCaptureFull":"etbCaptureRest");connect(capture,&QAction::triggered,this,[this,full]{if(captureEtbCalibration)captureEtbCalibration(full);});}}
    table_=new QTableWidget(block_.fields.size(),2,this);table_->setObjectName("parameters");table_->setFont(QFont("Segoe UI",10));table_->setFrameShape(QFrame::NoFrame);table_->horizontalHeader()->hide();table_->verticalHeader()->hide();table_->horizontalHeader()->setSectionResizeMode(QHeaderView::Stretch);table_->setSelectionMode(QAbstractItemView::SingleSelection);table_->setEditTriggers(QAbstractItemView::NoEditTriggers);
    for(int row=0;row<block_.fields.size();++row){const auto &f=block_.fields[row];table_->setItem(row,0,new QTableWidgetItem(f.label));
        if(f.choices==QStringList({"Disabled","Enabled"})&&f.minimum==0&&f.maximum==1){table_->item(row,0)->setForeground(QColor("#43cddd"));auto *check=new QCheckBox(table_);check->setObjectName(f.key);table_->setCellWidget(row,1,check);connect(check,&QCheckBox::toggled,this,[this]{if(!loading_){edited_=true;refresh();}});}
        else if(!f.choices.isEmpty()){auto *combo=new QComboBox(table_);combo->setObjectName(f.key);combo->addItems(f.choices);if(block_.key=="inputs.analog"||digitalInput(block_.key)||block_.key=="inputs.pressure"||pulseBlock(block_.key))SensorUi::choices(combo);table_->setCellWidget(row,1,combo);connect(combo,&QComboBox::currentIndexChanged,this,[this,row,combo]{if(loading_)return;
            const auto &field=block_.fields[row];const bool custom=connectorField(block_,field);
            if(custom&&combo->currentData().toInt()==-1){const int previous=combo->itemData(0).toInt();bool okay=false;const auto chosen=QInputDialog::getItem(this,tr("Customise connector assignment"),field.label,field.choices,previous,false,&okay);setValue(row,okay?field.choices.indexOf(chosen):previous);if(okay){edited_=true;refresh();}}else {if(block_.key=="inputs.pressure"){const int selected=combo->currentData().toInt();setValue(row,selected);}edited_=true;refresh();}
        });}
        else {auto *spin=new QDoubleSpinBox(table_);spin->setKeyboardTracking(false);spin->setButtonSymbols(QAbstractSpinBox::NoButtons);spin->setObjectName(f.key);spin->setRange(f.minimum,f.maximum);spin->setDecimals(f.scale==1000?3:f.scale==100?2:f.scale==10?1:0);spin->setSingleStep(1/f.scale);spin->setSuffix(f.unit.isEmpty()?QString{}:" "+f.unit);table_->setCellWidget(row,1,spin);connect(spin,&QDoubleSpinBox::valueChanged,this,[this]{if(!loading_){edited_=true;refresh();}});}
        table_->cellWidget(row,1)->setProperty("parameterRow",row);table_->cellWidget(row,1)->installEventFilter(this);for(auto *child:table_->cellWidget(row,1)->findChildren<QWidget*>()){child->setProperty("parameterRow",row);child->installEventFilter(this);}
        if(block_.key=="ignition.firing"&&row>=1&&row<=12)table_->item(row,0)->setForeground(QColor("#8de522"));setValue(row,f.initial);if(block_.key.endsWith(".outputs"))table_->setRowHidden(row,true);
    }
    table_->setStyleSheet("QTableWidget{background:#27292a;color:#eeeeee;font-family:'Segoe UI';font-size:10pt;font-weight:500;gridline-color:#777b79;selection-background-color:#078bda;} QTableWidget QComboBox,QTableWidget QDoubleSpinBox{background:transparent;border:0;border-radius:0;padding:0 4px;font-family:'Segoe UI';font-size:10pt;font-weight:500;} QTableWidget QComboBox::drop-down{border:0;background:transparent;width:14px;} QTableWidget QComboBox:disabled,QTableWidget QDoubleSpinBox:disabled{color:#92999a;} QTableWidget QDoubleSpinBox:focus{background:#eceee8;color:#172126;} QTableWidget QCheckBox{background:transparent;padding-left:4px;} QTableWidget QCheckBox::indicator{width:14px;height:14px;border:2px solid #38d3df;background:transparent;} QTableWidget QCheckBox::indicator:checked{background:#38d3df;}");
    for(int row=0;row<block_.fields.size();++row){const auto &f=block_.fields[row];QString color="#25c7f5";
        if(!f.choices.isEmpty()&&f.choices.size()!=2)color="#ec58c9";
        if(block_.key=="ignition.firing"&&f.key.startsWith("order"))color="#8bff00";
        if(block_.key.endsWith(".outputs")||block_.key=="inputs.pressure"||((block_.key=="vtec.setup"||(block_.key=="vvt.parameters"||block_.key=="vvt.cam2.parameters"))&&f.key=="output"))color="#8bff00";
        if(f.choices.size()==2)color="#31d4df";
        if(block_.key=="ignition.primary"&&(f.key=="angleLock"||f.key=="lockedAngle"))color="#f1e326";
        if (block_.key=="inputs.analog") {
            const QStringList colors{"#8bff00","#ec58c9","#25dce5","#ff761b","#25b8ff","#f1e326"};
            color=row<22?colors[(row/2)%6]:colors[0];
        }
        if (digitalInput(block_.key)||block_.key=="inputs.pressure"||pulseBlock(block_.key)) {
            color="#25dce5";
            table_->cellWidget(row,1)->setToolTip(f.key=="inputFilter"
                ? tr("Native blanking: None, Low 5 us, Medium 10 us, High 20 us.")
                : block_.help);
        }
        if((block_.key=="vvt.parameters"||block_.key=="vvt.cam2.parameters")){if(row<2||(row>=13&&row<=15))color="#8bff00";else if(row==2||row==16)color="#ec58c9";else if(row>=7&&row<=10)color="#ff761b";else if(row==11||row==12)color="#25b8ff";else color="#25dce5";}
        // Keep fixed fields in the project format, but leave them out of the editor.
        if (f.width == 0 && block_.key != "ignition.firing") {
            table_->setRowHidden(row,true);
            table_->cellWidget(row,1)->setEnabled(false);
        }
        if((block_.key=="vvt.pid"||block_.key=="vvt.cam2.pid"))color=row<3?"#ec58c9":row==5||row==6?"#ff761b":"#25dce5";
        table_->item(row,0)->setForeground(QColor(color));table_->cellWidget(row,1)->setStyleSheet(QString("*{color:%1;}QDoubleSpinBox:focus,QDoubleSpinBox:focus QLineEdit{color:#172126;}QDoubleSpinBox:disabled,QDoubleSpinBox:disabled QLineEdit,QComboBox:disabled{color:#93989a;}").arg(color));
        if(qobject_cast<QCheckBox*>(table_->cellWidget(row,1)))table_->cellWidget(row,1)->setStyleSheet(QString("QCheckBox::indicator{border:2px solid %1;background:transparent;}QCheckBox::indicator:checked{background:%1;}").arg(color));
    }
    if((block_.key=="vvt.parameters"||block_.key=="vvt.cam2.parameters")){auto *advanced=new QToolButton(this);advanced->setObjectName("vvtAdvanced");advanced->setText(tr("Output and activation conditions"));advanced->setToolButtonStyle(Qt::ToolButtonTextBesideIcon);advanced->setCheckable(true);advanced->setArrowType(Qt::RightArrow);layout->addWidget(advanced);for(int row=17;row<table_->rowCount();++row)table_->setRowHidden(row,true);connect(advanced,&QToolButton::toggled,this,[this,advanced](bool show){advanced->setArrowType(show?Qt::DownArrow:Qt::RightArrow);for(int row=17;row<table_->rowCount();++row)table_->setRowHidden(row,!show||(centralizedAssignments_&&assignmentField(block_.fields[row])));});}
    table_->verticalHeader()->setDefaultSectionSize((block_.key=="vvt.parameters"||block_.key=="vvt.cam2.parameters")?26:30);layout->addWidget(table_,1);if(auto *advanced=findChild<QToolButton*>("vvtAdvanced")){layout->removeWidget(advanced);layout->addWidget(advanced);}if(block_.key=="ignition.firing")setupProfile();status_=new QLabel(tr("Offline editing. Connect and synchronize the ECU before writing."),this);status_->setObjectName("parameterStatus");status_->setWordWrap(true);layout->addWidget(status_);save_=new QPushButton(tr("Write to ECU"),this);save_->setObjectName("parameterSave");layout->addWidget(save_,0,Qt::AlignLeft);connect(save_,&QPushButton::clicked,this,[this]{save();});status_->hide();
    if(block_.key.endsWith(".outputs")){
        auto *configure=new QPushButton(tr("Open Inputs and outputs"),this);
        configure->setObjectName("configureEngineAssignments");
        configure->setToolTip(tr("Open the shared engine profile to assign injectors and ignition outputs. Changes require an explicit Write to ECU."));
        layout->insertWidget(layout->indexOf(status_),configure,0,Qt::AlignLeft);
        connect(configure,&QPushButton::clicked,this,[this]{if(configureEngineAssignments)configureEngineAssignments();});
    }
    table_->setContextMenuPolicy(Qt::ActionsContextMenu);if(auto *capture=findChild<QAction*>("vvtCaptureReference"))table_->addAction(capture);writeContext_=new QAction(tr("Write to ECU (F2)"),table_);writeContext_->setObjectName("parameterWriteContext");table_->addAction(writeContext_);connect(writeContext_,&QAction::triggered,this,[this]{save();});if((block_.page==6||block_.page==9||block_.page==12)||block_.key=="ignition.primary"||block_.key=="inputs.analog"||digitalInput(block_.key)||block_.key=="inputs.pressure"||pulseBlock(block_.key)){table_->setContextMenuPolicy(Qt::ActionsContextMenu);auto *discard=new QAction(tr("Discard local edits / use ECU values"),table_);discard->setObjectName("primaryDiscard");table_->addAction(discard);connect(discard,&QAction::triggered,this,[this]{edited_=false;profileConflict_=false;load(profileHeader_,profileAux_,identity_,generation_,(block_.page==6||block_.page==9||block_.page==12)?base_:QByteArray{});});}edited_=false;refresh();
}
double ParameterWidget::value(int row)const{auto *w=table_->cellWidget(row,1);if(auto *check=qobject_cast<QCheckBox*>(w))return check->isChecked()?1:0;if(auto *c=qobject_cast<QComboBox*>(w))return (connectorField(block_,block_.fields[row]))?c->currentData().toInt():c->currentIndex();return qobject_cast<QDoubleSpinBox*>(w)->value();}
void ParameterWidget::setValue(int row,double v){if(auto *check=qobject_cast<QCheckBox*>(table_->cellWidget(row,1))){check->setChecked(v!=0);return;}if(auto *c=qobject_cast<QComboBox*>(table_->cellWidget(row,1))){const auto &f=block_.fields[row];if(connectorField(block_,f)){QSignalBlocker blocker(c);c->clear();c->addItem(f.choices.value(int(v)),int(v));if(block_.key=="inputs.pressure"&&v!=0)c->addItem(tr("Disabled"),0);c->addItem(tr("Customise..."),-1);c->setCurrentIndex(0);}else c->setCurrentIndex(int(v));}else qobject_cast<QDoubleSpinBox*>(table_->cellWidget(row,1))->setValue(v);}
void ParameterWidget::load(const QByteArray &h,const QByteArray &a,const QByteArray &identity,quint32 generation,const QByteArray &controls){
    if(h.size()!=256||a.size()!=256||identity.size()!=32||!generation)return;
    const auto sixth=controls.isEmpty()?QByteArray(256,0):controls;
    if((block_.page==6||block_.page==9||block_.page==12)){
        if(!(block_.page==12?EtbCodec::format(sixth):block_.page==9?Vvt2Codec::format(sixth):VtecCodec::format(sixth)))return;
        if((block_.key=="vvt.parameters"||block_.key=="vvt.cam2.parameters")&&edited_&&identity_==identity&&profileHeader_.size()==256){auto before=sixth,after=sixth;if(block_.page==9){Vvt2Codec::bind(before,profileHeader_);Vvt2Codec::bind(after,h);}else{VvtCodec::bind(before,profileHeader_);VvtCodec::bind(after,h);}if(before.mid(116,7)!=after.mid(116,7))profileConflict_=true;}
        if(!edited_||identity_!=identity)profileConflict_=false;else{const auto owned=ParameterCatalog::ownedMask(block_);for(int i=0;i<256;++i)if((quint8(base_[i])^quint8(sixth[i]))&quint8(owned[i]))profileConflict_=true;}
    }
    const auto project=projectEdits_&&identity_!=identity?editorState():QJsonObject{};
    const bool keep=edited_&&identity_==identity;
    if(profile_){
        if(keep&&(!profileHeader_.isEmpty())&&profileHeader_.mid(128)!=h.mid(128))profileConflict_=true;
        profileHeader_=h;profileAux_=a;
        if(!keep){profile_->load(h,a);profileConflict_=false;edited_=false;}
        else if(!profileConflict_)profile_->rebase(h,a);
        base_=h;identity_=identity;generation_=generation;syncProfile();if(!project.isEmpty()){QString ignored;restoreEditor(project,true,ignored);}refresh();return;
    }
    if(block_.key=="ignition.primary"||block_.key=="inputs.analog"||digitalInput(block_.key)||block_.key=="inputs.pressure"||pulseBlock(block_.key)){
        if(!keep)profileConflict_=false;
        else if(base_.size()==256){const auto mask=ParameterCatalog::ownedMask(block_);for(int i=0;i<256;++i)if((quint8(base_[i])^quint8(h[i]))&quint8(mask[i]))profileConflict_=true;if(block_.key=="ignition.primary"&&(base_[27]!=h[27]||base_.mid(128)!=h.mid(128)))profileConflict_=true;if(block_.key=="inputs.analog"&&base_[70]!=h[70])profileConflict_=true;if(block_.key=="inputs.pressure"&&base_[38]!=h[38])profileConflict_=true;if(pulseBlock(block_.key)&&base_[block_.key=="inputs.cam2"?57:82]!=h[block_.key=="inputs.cam2"?57:82])profileConflict_=true;if(digitalInput(block_.key)&&base_[block_.key=="inputs.cam1"?98:5]!=h[block_.key=="inputs.cam1"?98:5])profileConflict_=true;}
    }
    base_=block_.page==1?h:(block_.page==6||block_.page==9||block_.page==12)?sixth:a;profileHeader_=h;profileAux_=a;identity_=identity;generation_=generation;
    if(!keep){loading_=true;const bool extension=((block_.page==6||block_.page==9||block_.page==12)&&base_[0]==0)||(block_.key.startsWith("vvt.")&&base_[64]==0)||(block_.key=="inputs.pressure"&&base_[38]==0)||(pulseBlock(block_.key)&&base_[block_.key=="inputs.cam2"?57:82]==0)||(block_.key=="fuel.guard"&&base_[240]==0)||(block_.page==4&&(block_.key=="outputs.pwm"?base_[0]:base_[68])==0)||(block_.key=="fuel.corrections"&&base_.mid(103,25)==QByteArray(25,0));for(int i=0;i<block_.fields.size();++i)setValue(i,extension?block_.fields[i].initial:ParameterCatalog::value(block_.key.startsWith("vvt.")&&base_[64]&&base_[64]!=3?VvtCodec::advanced(base_):base_,block_.fields[i]));loading_=false;edited_=false;}
    if(block_.key.endsWith(".outputs")){
        const int count=quint8(h[129]);for(int i=0;i<table_->rowCount();++i){table_->setRowHidden(i,i>=count);table_->item(i,0)->setText(tr("Cylinder %1").arg(i+1));}
        if(block_.key=="coils.outputs"&&h[128]==3){QSet<int> seen;for(int i=0;i<count;++i){const int coil=quint8(h[161+8*i]);if(seen.contains(coil)){table_->setRowHidden(i,true);continue;}seen.insert(coil);for(int j=i+1;j<count;++j)if(h[161+8*j]==h[161+8*i])table_->item(i,0)->setText(tr("Cylinders %1 / %2").arg(i+1).arg(j+1));}}
    }if(!project.isEmpty()){QString ignored;restoreEditor(project,true,ignored);}refresh();
}
void ParameterWidget::status(const QString &text,bool important){status_->setText(text);status_->setVisible(important);table_->setToolTip(text);}
void ParameterWidget::setAvailable(bool available){if(available_==available)return;available_=available;refresh();}
bool ParameterWidget::assignmentField(const ParameterField &field) const {
    return (block_.key=="ignition.primary"&&field.key=="capture") || (block_.page==12&&(field.key.startsWith("input")||field.key=="bridge"))||block_.key.endsWith(".outputs")
        || ((block_.key=="vtec.setup"||(block_.key=="vvt.parameters"||block_.key=="vvt.cam2.parameters"))&&field.key=="output")
        || (block_.key=="fuel.flex"&&field.key=="input")
        || (block_.key=="inputs.pressure")
        || field.key=="vssInput"||field.key=="cam2Input";
}
bool ParameterWidget::cylinderAssignmentVisible(int row) const {
    if(base_.size()!=256||row<0||row>=quint8(base_[129]))return false;
    if(block_.key=="coils.outputs"&&base_[128]==3)
        for(int i=0;i<row;++i)if(base_[161+8*i]==base_[161+8*row])return false;
    return true;
}
bool ParameterWidget::editConnections(const QJsonObject &state,QString &error) {
    if (!isEnabled() || profileConflict_) {
        error=tr("ECU configuration changed or a transfer is in progress. Review the current values first.");
        return false;
    }
    return restoreEditor(state,true,error);
}
bool ParameterWidget::profileSectionPending(const QString &key) const {
    if (!profile_ || !edited_ || base_.size()!=256) return false;
    EngineProfileDraft confirmed;
    confirmed.load(base_,profileAux_);
    QByteArray mask;
    return profile_->sectionHeader(key,mask)!=confirmed.sectionHeader(key,mask);
}
void ParameterWidget::saveProfileSection(const QString &key) {
    if (!profile_ || !available_ || profileConflict_ || base_.size()!=256 || !writeRequested) return;
    if (!base_[128]) {save();return;} // First write initializes the complete engine profile.
    const bool cylinderOutputs=key=="fuel.connections" || key=="ignition.connections";
    if (cylinderOutputs && (profile_->count()!=quint8(base_[129]) || profile_->operation!=quint8(base_[156]))) {
        status(tr("Write the new cylinder count and operating mode in Engine and cylinders first."));
        return;
    }
    QByteArray mask;
    const auto desired=profile_->sectionHeader(key,mask);
    if (desired.isEmpty() || desired==base_) return;
    EngineProfileDraft merged;
    merged.load(desired,profileAux_);
    QString error;
    if (merged.build(error).isEmpty()) {status(error);return;}
    writeRequested(1,desired,mask);
}
void ParameterWidget::acknowledgeProfileSection(const QByteArray &desired,const QByteArray &mask) {
    if (!profile_ || mask.size()!=256 || mask[128]) {saved();return;}
    for (int i=128;i<256;++i) if(mask[i]) profileHeader_[i]=desired[i];
    base_=profileHeader_;
    profile_->rebase(base_,profileAux_);
    EngineProfileDraft confirmed;
    confirmed.load(base_,profileAux_);
    edited_=profile_->json()!=confirmed.json();
    refresh();
}
void ParameterWidget::centralizeAssignments(){
    centralizedAssignments_=true;
    if(assignments_){assignments_->setColumnHidden(1,true);assignments_->setColumnHidden(2,true);}
    refresh();
}
void ParameterWidget::refresh(){
    if (!save_ || loading_) return;
    if(centralizedAssignments_)
        for(int i=0;i<block_.fields.size();++i)
            if(assignmentField(block_.fields[i]))table_->setRowHidden(i,true);
    bool pending = false;
    if (edited_ && base_.size() == 256) {
        if (profile_) {
            EngineProfileDraft confirmed;
            confirmed.load(profileHeader_,profileAux_);
            pending = profile_->json() != confirmed.json();
        } else {
            const bool extension=((block_.page==6||block_.page==9||block_.page==12)&&base_[0]==0)||(block_.key.startsWith("vvt.")&&base_[64]==0)||(block_.key=="inputs.pressure"&&base_[38]==0)||(pulseBlock(block_.key)&&base_[block_.key=="inputs.cam2"?57:82]==0)||(block_.key=="fuel.guard"&&base_[240]==0)||(block_.page==4&&(block_.key=="outputs.pwm"?base_[0]:base_[68])==0)||(block_.key=="fuel.corrections"&&base_.mid(103,25)==QByteArray(25,0));
            const auto baseline = block_.key.startsWith("vvt.") && base_[64] && base_[64] != 3
                ? VvtCodec::advanced(base_) : base_;
            for (int i = 0; i < block_.fields.size(); ++i) {
                const auto &field = block_.fields[i];
                if (field.width && (!block_.key.endsWith(".outputs") || cylinderAssignmentVisible(i)) &&
                    qAbs(value(i) - (extension ? field.initial : ParameterCatalog::value(baseline, field))) > 0.000001) {
                    pending = true;
                    break;
                }
            }
        }
    }
    showPendingWrite(save_, pending);

    if((block_.key=="vvt.parameters"||block_.key=="vvt.cam2.parameters")||(block_.key=="vvt.pid"||block_.key=="vvt.cam2.pid")){
        const bool newer=identity_.isEmpty()||(identity_.size()==32&&(identity_[19]==char(255)||VvtCodec::advancedSupported(identity_)));
        for(int i=0;i<block_.fields.size();++i){const auto &f=block_.fields[i];auto *w=table_->cellWidget(i,1);
            if(f.key=="oilTemp")continue;
            if(f.offset>=124)w->setEnabled(newer);
            if(f.key=="overriddenDc")w->setEnabled(newer&&findChild<QCheckBox*>("overrideDc")->isChecked());
            if(f.key=="overriddenTarget")w->setEnabled(newer&&findChild<QCheckBox*>("overrideTarget")->isChecked());
            if(f.key=="tableSource"){auto *combo=qobject_cast<QComboBox*>(w);auto *model=qobject_cast<QStandardItemModel*>(combo->model());model->item(1)->setEnabled(identity_.isEmpty()||identity_[19]==char(255)||VvtCodec::tableSupported(identity_));model->item(2)->setEnabled(newer);}
        }
    }
    if(block_.key=="fuel.target"){auto *source=table_->cellWidget(1,1);source->setEnabled(identity_.isEmpty()||(identity_.size()==32&&(quint8(identity_[18])&64)));source->setToolTip(tr("Write the AFR Target table first, then explicitly enable this source and the lambda target strategy. Requires supporting firmware."));}
    if(block_.key=="ignition.primary"){const bool lock=identity_.size()==32&&(quint8(identity_[19])&128);for(int i=0;i<block_.fields.size();++i)if(block_.fields[i].key=="angleLock"||block_.fields[i].key=="lockedAngle"){table_->cellWidget(i,1)->setEnabled(lock||identity_.isEmpty());table_->cellWidget(i,1)->setToolTip(lock?tr("Disable ignition angle lock after timing-light calibration."):tr("Requires ECU firmware with ignition angle lock support."));}}
const bool profile=block_.key=="inputs.analog"||digitalInput(block_.key)||block_.key=="inputs.pressure"||pulseBlock(block_.key)||profile_.has_value()||block_.page!=1||block_.key=="ignition.primary"||(base_.size()==256&&quint8(base_[128])>=1&&quint8(base_[128])<=3);const bool supported=((block_.page!=6&&block_.page!=9&&block_.page!=12)||(block_.page==12?EtbCodec::supported(identity_):block_.page==9?Vvt2Codec::supported(identity_):block_.key.startsWith("vvt.")?VvtCodec::supported(identity_):VtecCodec::supported(identity_)))&&(block_.key!="inputs.pressure"||SensorCalibrationCodec::pressureSupported(identity_))&&(block_.key!="fuel.guard"||(identity_.size()==32&&(quint8(identity_[19])&64)))&&(block_.key!="inputs.analog"||SensorCalibrationCodec::inputFilterSupported(identity_))&&(!digitalInput(block_.key)||(block_.key=="inputs.cam1"?SensorCalibrationCodec::camInputSupported(identity_):SensorCalibrationCodec::primaryInputSupported(identity_)))&&(!pulseBlock(block_.key)||(block_.key=="inputs.cam2"?Cam2Codec::supported(identity_):VssCodec::supported(identity_)));save_->setEnabled(available_&&base_.size()==256&&profile&&!profileConflict_&&supported);if(!available_)status(tr("Offline or ECU operation in progress. Edits are retained."),false);else if(!supported)status((block_.page==6||block_.page==9||block_.page==12)?tr("This control requires supporting ECU firmware."):block_.key=="inputs.pressure"?tr("Pressure acquisition requires supporting firmware."):pulseBlock(block_.key)?tr("Digital pulse acquisition requires newer firmware."):digitalInput(block_.key)?tr("Digital input filtering requires newer firmware. Electrical settings are hardware controlled."):block_.key=="inputs.analog"?tr("Analog input filters require newer firmware. Pull resistors are fixed hardware."):tr("This ECU firmware does not support Lambda guard. Update firmware before writing this block."));else if(profileConflict_)status(tr("ECU parameters or assignments changed while editing. Right-click the table and discard local edits before writing."));else if(!profile)status(tr("A configured engine profile is required; injector/coil assignments are not generated automatically."));else if(block_.key=="ignition.primary"&&findChild<QCheckBox*>("angleLock")->isChecked())status(tr("IGNITION ANGLE LOCK selected. Write to apply; disable and write again after timing-light calibration. Outputs are not armed by this window."));else status(tr("Synchronized ECU data. Writing affects only this parameter block; other window edits are separate."),false);if(writeContext_)writeContext_->setEnabled(save_->isEnabled());}
void ParameterWidget::save(){if((block_.page==6||block_.page==9||block_.page==12)&&(profileConflict_||!(block_.page==12?EtbCodec::supported(identity_):block_.page==9?Vvt2Codec::supported(identity_):block_.key.startsWith("vvt.")?VvtCodec::supported(identity_):VtecCodec::supported(identity_)))){refresh();return;}if(!available_||base_.size()!=256||!writeRequested)return;if(block_.key=="fuel.target"&&value(1)!=((SensorCalibrationCodec::u16(base_,70)&4096)?1:0)&&(identity_.size()!=32||!(quint8(identity_[18])&64))){status(tr("RPM/MAP target table requires newer firmware."));return;}if(block_.key=="inputs.pressure"&&(profileConflict_||!SensorCalibrationCodec::pressureSupported(identity_))){refresh();return;}if(pulseBlock(block_.key)&&(profileConflict_||!(block_.key=="inputs.cam2"?Cam2Codec::supported(identity_):VssCodec::supported(identity_)))){refresh();return;}if(digitalInput(block_.key)&&(profileConflict_||!(block_.key=="inputs.cam1"?SensorCalibrationCodec::camInputSupported(identity_):SensorCalibrationCodec::primaryInputSupported(identity_)))){refresh();return;}if(block_.key=="inputs.analog"&&(profileConflict_||identity_.size()!=32||!(quint8(identity_[18])&2))){refresh();return;}if(block_.key=="fuel.guard"&&(identity_.size()!=32||!(quint8(identity_[19])&64))){refresh();return;}if(!available_||base_.size()!=256||!writeRequested)return;
    if(block_.key=="ignition.primary"){
        if(profileConflict_){refresh();return;}
        if(!(quint8(identity_[19])&128)&&(findChild<QCheckBox*>("angleLock")->isChecked()!=(base_[28]!=0)||findChild<QDoubleSpinBox*>("lockedAngle")->value()!=qint16(SensorCalibrationCodec::u16(base_,30))/100.0)){status(tr("This ECU firmware cannot apply ignition angle lock settings. Update firmware before writing these edits."));return;}
    }
    auto desired=base_;
    if(block_.key=="outputs.pwm" && desired[0]==0)desired=SensorCalibrationCodec::tpsDefaults();
    else if(block_.key!="outputs.pwm"&&block_.page==4&&desired[68]==0)desired=SensorCalibrationCodec::featureDefaults(SensorCalibrationCodec::initialAux(SensorKind::Iat,desired));
    auto mask=ParameterCatalog::ownedMask(block_);
    if(block_.key=="inputs.pressure"){if(!SensorCalibrationCodec::pressureFormat(base_)){status(tr("Invalid pressure configuration."));return;}desired=SensorCalibrationCodec::pressureDefaults(desired);mask[38]=char(255);if(base_[38]==0)for(int i=38;i<57;++i)mask[i]=char(quint8(mask[i])|(quint8(desired[i])^quint8(base_[i])));}
    if(block_.key=="inputs.cam2"){if(!Cam2Codec::format(base_)){status(tr("Invalid CAM 2 configuration."));return;}desired=Cam2Codec::defaults(desired);mask[57]=char(255);if(base_[57]==0)for(int i=57;i<64;++i)mask[i]=char(quint8(mask[i])|(quint8(desired[i])^quint8(base_[i])));}
    else if(pulseBlock(block_.key)){if(!VssCodec::format(base_)){status(tr("Invalid VSS configuration."));return;}desired=VssCodec::defaults(desired);mask[82]=char(255);if(base_[82]==0)for(int i=82;i<96;++i)mask[i]=char(quint8(mask[i])|(quint8(desired[i])^quint8(base_[i])));}
    // Initializing an absent extension is explicit only on Write; existing blocks
    // are always preserved bit-for-bit outside this block's fields.
    if(block_.page==4&&(block_.key=="outputs.pwm"?base_[0]:base_[68])==0)for(int i=0;i<256;++i)mask[i]=char(quint8(mask[i])|(quint8(desired[i])^quint8(base_[i])));
    if(block_.key=="inputs.analog"){desired[70]=1;mask[70]=char(255);}
    if(digitalInput(block_.key)){const int version=block_.key=="inputs.cam1"?98:5;desired[version]=1;mask[version]=char(255);}
    if(block_.key=="fuel.guard"){desired[240]=1;mask[240]=char(255);}
    if(block_.key=="fuel.corrections"&&base_.mid(103,25)==QByteArray(25,0)){
        SensorCalibrationCodec::put(desired,104,400);SensorCalibrationCodec::put(desired,106,10000);SensorCalibrationCodec::put(desired,108,10000);
        for(int i=104;i<112;++i)mask[i]=char(quint8(mask[i])|(quint8(desired[i])^quint8(base_[i])));
    }
    if(profile_){
        if(profileConflict_){refresh();return;}QString error;const auto header=profile_->build(error);if(header.isEmpty()){status(error);return;}
        QByteArray owned(256,0);for(int i=128;i<256;++i)owned[i]=char(255);writeRequested(1,header,owned);return;
    }
    if(block_.key=="coils.outputs"&&base_[128]==3){
        for(int i=0;i<quint8(base_[129]);++i)if(cylinderAssignmentVisible(i)){const int port=int(value(i));desired[161+8*i]=char(port);for(int j=i+1;j<quint8(base_[129]);++j)if(base_[161+8*j]==base_[161+8*i])desired[161+8*j]=char(port);}
        EngineProfileDraft checked;checked.load(desired,profileAux_);QString error;if(checked.build(error).isEmpty()){status(error);return;}writeRequested(1,desired,mask);return;
    }
    if((block_.page==6||block_.page==9||block_.page==12)){
        if(desired[0]==0)desired=block_.page==12?EtbCodec::defaults():block_.page==9?Vvt2Codec::defaults():VtecCodec::defaults();
        if(block_.key.startsWith("vvt.")){
            desired=VvtCodec::defaults(desired);
            if(VvtCodec::advancedSupported(identity_)){const auto before=desired;desired=VvtCodec::advanced(desired,!base_[64]);for(int i=64;i<256;++i)mask[i]=char(quint8(mask[i])|(quint8(before[i])^quint8(desired[i])));}
        }
        if((block_.key=="vvt.parameters"||block_.key=="vvt.cam2.parameters")){if(block_.page==9)Vvt2Codec::bind(desired,profileHeader_);else VvtCodec::bind(desired,profileHeader_);for(int i=116;i<123;++i)mask[i]=char(255);}
        mask[0]=char(255);
        if(base_[0]==0||(block_.key.startsWith("vvt.")&&base_[64]==0))for(int i=0;i<256;++i)mask[i]=char(quint8(mask[i])|(quint8(desired[i])^quint8(base_[i])));
    }
    if(block_.key.startsWith("vvt.")&&!VvtCodec::advancedSupported(identity_)){
        const auto compatible=VvtCodec::advanced(desired);for(int i=0;i<block_.fields.size();++i)if(block_.fields[i].offset>=124){if(value(i)!=ParameterCatalog::value(compatible,block_.fields[i])){status(tr("These VVT parameters require newer ECU firmware."));return;}for(int n=0;n<block_.fields[i].width;++n)mask[block_.fields[i].offset+n]=0;}
    }
    for(int i=0;i<block_.fields.size();++i)if(!(block_.key.startsWith("vvt.")&&block_.fields[i].offset>=124&&!VvtCodec::advancedSupported(identity_))&&!( block_.key=="ignition.primary"&&(block_.fields[i].key=="angleLock"||block_.fields[i].key=="lockedAngle")&&!(quint8(identity_[19])&128))&&!(block_.key.endsWith(".outputs")&&i>=quint8(base_[129]))&&!ParameterCatalog::put(desired,block_.fields[i],value(i))){status(tr("Invalid parameter value."));return;}
    if (block_.key == "outputs.pwm" && (desired[1] || desired[3])) {
        if (!profileHeader_[128] || !desired[5]) {
            status(tr("Configure the engine profile and TPS before enabling PWM control."));
            return;
        }
        QSet<int> occupied;
        for (int offset : {150, 151, 152}) occupied.insert(quint8(profileHeader_[offset]));
        for (int cylinder = 0; cylinder < qMin(12, int(quint8(profileHeader_[129]))); ++cylinder)
            occupied.insert(1 + quint8(profileHeader_[160 + 8*cylinder]));
        for (int mode : {1, 3}) {
            if (!desired[mode]) continue;
            const int channel = quint8(desired[mode+1]);
            if (!channel || occupied.contains(channel)) {
                status(tr("Select a free low-side output for each enabled PWM function."));
                return;
            }
            occupied.insert(channel);
        }
    }
    if((block_.key=="vvt.parameters"||block_.key=="vvt.cam2.parameters")&&desired[123]&&desired[64]<2){if(!VvtCodec::tableSupported(identity_)){status(tr("RPM/MAP VVT target requires supporting ECU firmware."));return;}desired[64]=2;mask[64]=char(255);}
    if(block_.key=="inputs.pressure"){QString error;for(auto kind:{SensorKind::FuelPressure,SensorKind::OilPressure})if(!SensorCalibrationCodec::permitted(kind,desired,desired,desired,profileAux_,error)){status(error);return;}}
    if(block_.key=="ignition.primary"&&(desired[28]!=0||SensorCalibrationCodec::u16(desired,30)!=0)){desired[27]=1;mask[27]=char(255);}
    if(block_.key=="ignition.primary"&&desired[28]!=0&&(!desired[2]||!desired[128])){status(tr("Configure the engine profile and enable trigger capture before enabling ignition angle lock."));return;}
    if(block_.page==1&&block_.key!="ignition.primary"&&block_.key!="inputs.analog"&&!digitalInput(block_.key)&&block_.key!="inputs.pressure"&&!pulseBlock(block_.key)&&quint8(base_[128])==0){status(tr("A configured engine profile is required. This window does not invent injector/coil assignments."));return;}
    if(block_.page==1&&quint8(desired[128])>=1&&quint8(desired[128])<=3){EngineProfileDraft checked;checked.load(desired,profileAux_);QString error;if(checked.build(error).isEmpty()){status(error);return;}}
    if(block_.page==6){QString error;if(!VtecCodec::allowed(desired,profileHeader_,profileAux_,error)||!VvtCodec::allowed(desired,profileHeader_,profileAux_,error)){status(error);return;}}
    writeRequested(block_.page,desired,mask);
}
QJsonObject ParameterWidget::editorState()const{QJsonObject values;for(int i=0;i<block_.fields.size();++i)values[block_.fields[i].key]=value(i);QJsonObject state{{"values",values}};if(profile_){state["engineProfile"]=profile_->json();values["cylinders"]=profile_->count();values["invert"]=profile_->inverted?1:0;for(int i=0;i<12;++i)values[QString("order%1").arg(i)]=i<profile_->count()?profile_->order.value(i,-1)+1:0;state["values"]=values;}return state;}
bool ParameterWidget::restoreEditor(const QJsonObject &state,bool apply,QString &error){
    auto values=state["values"].toObject();if(block_.key=="fuel.target"&&!values.contains("tableTarget"))values["tableTarget"]=0;if(block_.key=="vvt.target"&&!values.contains("tableSource"))values["tableSource"]=0;if(values.size()!=block_.fields.size()){error="Missing parameter values: "+block_.key;return false;}QByteArray test(256,0);
    for(const auto &f:block_.fields)if(!values[f.key].isDouble()||!ParameterCatalog::put(test,f,values[f.key].toDouble())||(!f.choices.isEmpty()&&(values[f.key].toDouble()!=std::floor(values[f.key].toDouble())||values[f.key].toDouble()>=f.choices.size()))){error="Invalid parameter: "+block_.key+" / "+f.key;return false;}
    auto draft=profile_;if(draft&&(!state["engineProfile"].isObject()||!draft->import(state["engineProfile"].toObject(),error,true)))return false;
    if(!apply)return true;loading_=true;if(draft){profile_=draft;syncProfile();}else for(int i=0;i<block_.fields.size();++i)setValue(i,values[block_.fields[i].key].toDouble());loading_=false;edited_=true;profileConflict_=false;refresh();return true;
}
void ParameterWidget::defaults(){
    if(QMessageBox::question(this,tr("Restore block defaults"),tr("Replace this window's values with reference defaults? Nothing is sent to the ECU until Write to ECU."))!=QMessageBox::Yes)return;
    if(profile_){for(int i=0;i<profile_->count();++i)profile_->setOrder(i,i);profile_->inverted=false;
        // Reset only firing order/phase; preserve wiring, fuel, dwell and trigger geometry.
        syncProfile();edited_=true;return;}
    loading_=true;for(int i=0;i<block_.fields.size();++i)if(!centralizedAssignments_||!assignmentField(block_.fields[i]))setValue(i,block_.fields[i].initial);loading_=false;edited_=true;refresh();
}
void ParameterWidget::file(bool writing){const auto path=writing?QFileDialog::getSaveFileName(this,tr("Save parameters"),{},tr("Tunuino parameters (*.tnparams)")):QFileDialog::getOpenFileName(this,tr("Open parameters"),{},tr("Tunuino parameters (*.tnparams)"));if(path.isEmpty())return;
    if(writing){QJsonObject values;for(int i=0;i<block_.fields.size();++i)values[block_.fields[i].key]=value(i);QJsonObject doc{{"format","tunuino-parameters-v1"},{"block",block_.key},{"values",values}};if(profile_)doc["engineProfile"]=profile_->json();QSaveFile file(path);const auto bytes=QJsonDocument(doc).toJson();if(!file.open(QIODevice::WriteOnly)||file.write(bytes)!=bytes.size()||!file.commit())QMessageBox::warning(this,tr("Parameters"),tr("Could not save parameters."));return;}
    QFile file(path);if(!file.open(QIODevice::ReadOnly)||file.size()>65536)return;QJsonParseError error;const auto doc=QJsonDocument::fromJson(file.readAll(),&error).object();auto values=doc["values"].toObject();if(block_.key=="fuel.target"&&!values.contains("tableTarget"))values["tableTarget"]=0;if(block_.key=="vvt.target"&&!values.contains("tableSource"))values["tableSource"]=0;bool valid=error.error==QJsonParseError::NoError&&doc["format"]=="tunuino-parameters-v1"&&doc["block"]==block_.key&&values.size()==block_.fields.size();QByteArray sample(256,0);
    for(const auto &f:block_.fields)valid&=values[f.key].isDouble()&&ParameterCatalog::put(sample,f,values[f.key].toDouble())&&(f.choices.isEmpty()||(values[f.key].toDouble()>=0&&values[f.key].toDouble()<f.choices.size()&&std::floor(values[f.key].toDouble())==values[f.key].toDouble()));if(!valid){QMessageBox::warning(this,tr("Parameters"),tr("File format, block or parameter values do not match this window."));return;}if(profile_){QString error;auto draft=*profile_;if(doc.contains("engineProfile")){if(!draft.import(doc["engineProfile"].toObject(),error)){QMessageBox::warning(this,tr("Engine profile"),error);return;}}
        else {draft.resize(values["cylinders"].toInt());for(int i=0;i<draft.count();++i)draft.setOrder(i,values[QString("order%1").arg(i)].toInt()-1);draft.inverted=values["invert"].toInt()!=0;}
        *profile_=draft;syncProfile();edited_=true;return;}
    loading_=true;for(int i=0;i<block_.fields.size();++i)if(!centralizedAssignments_||!assignmentField(block_.fields[i]))setValue(i,values[block_.fields[i].key].toDouble());loading_=false;edited_=true;refresh();
}
QSize ParameterWidget::sizeHint()const{int rows=0;for(int i=0;i<table_->rowCount();++i)if(!table_->isRowHidden(i))++rows;return QSize(650,qBound(200,rows*30+86+(block_.key=="ignition.primary"?24:0),610));}
bool ParameterWidget::eventFilter(QObject *object,QEvent *event){
    if(object->property("parameterRow").isValid()){
        const int row=object->property("parameterRow").toInt();if(event->type()==QEvent::FocusIn)table_->setCurrentCell(row,0);
        if(auto *spin=qobject_cast<QDoubleSpinBox*>(table_->cellWidget(row,1))){if(event->type()==QEvent::FocusIn)spin->setButtonSymbols(QAbstractSpinBox::UpDownArrows);if(event->type()==QEvent::FocusOut)spin->setButtonSymbols(QAbstractSpinBox::NoButtons);}
    }
    return QWidget::eventFilter(object,event);
}
void ParameterWidget::setupProfile(){
    profile_.emplace();profile_->load({},{});
    auto *layout=static_cast<QVBoxLayout*>(this->layout());
    auto *toggle=new QToolButton(this);toggle->setObjectName("engineProfileToggle");toggle->setText(tr("Engine mode and timing"));toggle->setToolButtonStyle(Qt::ToolButtonTextBesideIcon);toggle->setArrowType(Qt::RightArrow);toggle->setCheckable(true);layout->addWidget(toggle,0,Qt::AlignLeft);auto *advancedAction=new QAction(tr("Cylinder timing"),table_);advancedAction->setCheckable(true);table_->addAction(advancedAction);connect(advancedAction,&QAction::toggled,toggle,&QToolButton::setChecked);connect(toggle,&QToolButton::toggled,advancedAction,&QAction::setChecked);
    advanced_=new QGroupBox(tr("Engine mode and timing"),this);advanced_->setObjectName("engineProfileAdvanced");auto *form=new QFormLayout(advanced_);
    auto *note=new QLabel(tr("A cylinder-count change proposes evenly spaced firing angles. Verify the actual engine angles below. New cylinders have no outputs assigned. All editing is local until Write to ECU."),advanced_);note->setWordWrap(true);form->addRow(note);
    operation_=new QComboBox(advanced_);operation_->setObjectName("engineOperation");operation_->addItems({tr("Sequential / individual coils"),tr("Semi-sequential / wasted COP"),tr("Batch / wasted COP"),tr("Semi-sequential / shared coils"),tr("Batch / shared coils")});form->addRow(tr("Injection / ignition mode"),operation_);
    connect(operation_,&QComboBox::currentIndexChanged,this,[this](int index){if(!loading_){profile_->operation=index;edited_=true;syncProfile();}});
    const QStringList labels{tr("Required fuel ms"),tr("Dwell ms"),tr("Injector dead time ms"),tr("Maximum injection time ms"),tr("Tooth zero angle °"),tr("First cam window tooth"),tr("Last cam window tooth")};
    const double low[]={.1,.1,0,.1,0,0,0},high[]={30,5,5,20,719.99,119,119};
    for(int i=0;i<labels.size();++i){auto *spin=new QDoubleSpinBox(advanced_);spin->setObjectName(QString("engineProfileValue%1").arg(i));spin->setRange(low[i],high[i]);spin->setDecimals(i<4?3:i==4?2:0);spin->setSingleStep(i<4?.001:i==4?.01:1);profileValues_<<spin;form->addRow(labels[i],spin);
        connect(spin,&QDoubleSpinBox::valueChanged,this,[this,i](double value){if(loading_)return;const int n=int(std::lround(value*(i<4?1000:i==4?100:1)));switch(i){case 0:profile_->requiredFuel=n;break;case 1:profile_->dwell=n;break;case 2:profile_->deadTime=n;break;case 3:profile_->maximumInjection=n;break;case 4:profile_->toothZero=quint32(n);break;case 5:profile_->camFirst=n;break;case 6:profile_->camLast=n;break;}edited_=true;refresh();});
    }
    assignments_=new QTableWidget(0,4,advanced_);assignments_->setObjectName("engineProfileAssignments");assignments_->setHorizontalHeaderLabels({tr("Cylinder"),tr("Injector"),tr("Ignition"),tr("TDC °")});assignments_->verticalHeader()->hide();assignments_->horizontalHeader()->setSectionResizeMode(QHeaderView::Stretch);assignments_->setEditTriggers(QAbstractItemView::NoEditTriggers);assignments_->setMinimumHeight(180);form->addRow(assignments_);auto *scroll=new QScrollArea(this);scroll->setObjectName("engineProfileScroll");scroll->setWidgetResizable(true);scroll->setFrameShape(QFrame::NoFrame);scroll->setMinimumHeight(120);scroll->setMaximumHeight(300);scroll->setWidget(advanced_);layout->addWidget(scroll);scroll->hide();
    connect(toggle,&QToolButton::toggled,this,[scroll,toggle](bool shown){scroll->setVisible(shown);toggle->setArrowType(shown?Qt::DownArrow:Qt::RightArrow);});
    connect(qobject_cast<QDoubleSpinBox*>(table_->cellWidget(0,1)),&QDoubleSpinBox::valueChanged,this,[this](double n){if(loading_)return;profile_->resize(int(n));edited_=true;syncProfile();});
    for(int i=0;i<12;++i)connect(qobject_cast<QComboBox*>(table_->cellWidget(i+1,1)),&QComboBox::currentIndexChanged,this,[this,i](int cylinder){if(loading_||i>=profile_->count())return;profile_->setOrder(i,cylinder-1);edited_=true;syncProfile();});
    connect(qobject_cast<QCheckBox*>(table_->cellWidget(13,1)),&QCheckBox::toggled,this,[this](bool on){if(!loading_){profile_->inverted=on;edited_=true;refresh();}});
    table_->setContextMenuPolicy(Qt::ActionsContextMenu);auto *discard=new QAction(tr("Discard local edits / use ECU values"),table_);table_->addAction(discard);connect(discard,&QAction::triggered,this,[this]{discardProfileEdits();});syncProfile();
}
void ParameterWidget::showEngineAssignments(){
    if(auto *toggle=findChild<QToolButton*>("engineProfileToggle"))toggle->setChecked(true);
    if(assignments_)assignments_->setFocus(Qt::OtherFocusReason);
}
void ParameterWidget::discardProfileEdits(){if(profileHeader_.size()!=256)return;profile_->load(profileHeader_,profileAux_);profileConflict_=false;edited_=false;syncProfile();refresh();}
void ParameterWidget::syncProfile(){
    if(!profile_)return;loading_=true;const int count=profile_->count();setValue(0,count);table_->cellWidget(0,1)->setEnabled(true);
    for(int i=0;i<12;++i){setValue(i+1,i<count?profile_->order.value(i,-1)+1:0);table_->setRowHidden(i+1,i>=qMax(8,count));table_->cellWidget(i+1,1)->setEnabled(i<count);}setValue(13,profile_->inverted?1:0);
    operation_->setCurrentIndex(profile_->operation);const double v[]={profile_->requiredFuel/1000.0,profile_->dwell/1000.0,profile_->deadTime/1000.0,profile_->maximumInjection/1000.0,profile_->toothZero/100.0,double(profile_->camFirst),double(profile_->camLast)};for(int i=0;i<profileValues_.size();++i)profileValues_[i]->setValue(v[i]);
    assignments_->setRowCount(count);const int ls[]={3,15,4,16,5,6,7,19,8,20,9,21,10,11,12,23},ign[]={35,34,22,33,32,31,30,29,28,27,26,25};
    for(int i=0;i<count;++i){assignments_->setItem(i,0,new QTableWidgetItem(tr("Cylinder %1").arg(i+1)));
        for(int column=1;column<=2;++column){const bool spark=column==2;const int channel=spark?profile_->cylinders[i].coil:profile_->cylinders[i].injector;auto *combo=new QComboBox(assignments_);combo->setObjectName(QString("engine%1%2").arg(spark?"Coil":"Injector").arg(i));combo->addItem(channel<0?tr("Not assigned"):QString("%1%2 - J102 / %3").arg(spark?"IGN":"LS").arg(channel+1).arg(spark?ign[channel]:ls[channel]));combo->addItem(tr("Customise..."));assignments_->setCellWidget(i,column,combo);
            connect(combo,&QComboBox::activated,this,[this,i,spark](int index){if(index!=1)return;QStringList choices{tr("Not assigned")};const int pinsLs[]={3,15,4,16,5,6,7,19,8,20,9,21,10,11,12,23},pinsIgn[]={35,34,22,33,32,31,30,29,28,27,26,25};for(int port=0;port<(spark?12:16);++port)choices<<QString("%1%2 - J102 / %3").arg(spark?"IGN":"LS").arg(port+1).arg(spark?pinsIgn[port]:pinsLs[port]);bool okay=false;const auto choice=QInputDialog::getItem(this,tr("Customise output"),tr("Cylinder %1").arg(i+1),choices,(spark?profile_->cylinders[i].coil:profile_->cylinders[i].injector)+1,false,&okay);if(okay){QString error;if(!profile_->assign(i,spark,choices.indexOf(choice)-1,error))QMessageBox::warning(this,tr("Output assignment"),error);else edited_=true;}QTimer::singleShot(0,this,[this]{syncProfile();});});
        }
        auto *tdc=new QDoubleSpinBox(assignments_);tdc->setObjectName(QString("engineTdc%1").arg(i));tdc->setRange(0,719.99);tdc->setDecimals(2);tdc->setValue(profile_->cylinders[i].tdc/100.0);assignments_->setCellWidget(i,3,tdc);connect(tdc,&QDoubleSpinBox::editingFinished,this,[this,i,tdc]{if(!loading_){profile_->setTdc(i,quint32(std::lround(tdc->value()*100)));edited_=true;QTimer::singleShot(0,this,[this]{syncProfile();});}});
    }
    loading_=false;
    if(status_&&save_)refresh();
}

}
