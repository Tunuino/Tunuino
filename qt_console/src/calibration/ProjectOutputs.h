#pragma once
#include "ProteusPinoutData.h"
#include "UaefiPinoutData.h"
#include <QComboBox>
#include <QFormLayout>
#include <QJsonObject>
#include <QLabel>
#include <QSpinBox>
#include <QSet>
#include <QMap>
#include <QVBoxLayout>
#include <functional>

namespace tunuino {
struct OutputSetting { QString name, unit; int minimum, maximum, initial; };
struct ProjectOutput { QString key, title, interface; QList<OutputSetting> fields; };

inline QList<ProjectOutput> projectOutputs(bool uaefi) {
    const OutputSetting frequency{"Frequency","Hz",1,1000,100}, duty{"Duty cycle","%",0,100,0};
    QList<ProjectOutput> list{
        {"ac","AC clutch","Clutch relay control",{{"Cut above throttle","%",0,100,100},{"Restart delay","s",0,120,0}}},
        {"speed","Speedometer output","Pulse input on instrument cluster",{{"Pulses per kilometre","",1,65535,1000}}},
        {"tach","Tacho output","Pulse input on instrument cluster",{{"Pulses per two crank revolutions","",1,24,4}}},
        {"alternator","Alternator","External regulator with a PWM command input", {frequency,{"Target voltage","mV",10000,16000,14000}}},
        {"water","Electric water pump","External pump controller with PWM input",{frequency,{"Minimum duty","%",0,100,0}}},
        {"frequency","Frequency output","Fixed-frequency pulse signal",{frequency,duty}},
        {"steering","Power steering","Enable relay for an external steering controller",{{"Enable above engine speed","rpm",0,5000,0}}},
        {"generic","PWM","General-purpose PWM signal",{frequency,duty}}
    };
    if (uaefi) {
        list.append({"pump","Fuel pump","Fuel pump relay",{{"Prime time","ms",0,30000,0}}});
        list.append({"fan","Coolant fan","Cooling fan relay",{{"Switch-on temperature","°C",0,150,95},{"Hysteresis","°C",1,50,5}}});
        list.append({"main","Main relay","Main relay control",{{"Switch-off delay","ms",0,60000,0}}});
        list.append({"idle","Idle valve PWM","PWM idle actuator",{frequency}});
        list.append({"boost","Boost solenoid PWM","PWM boost solenoid",{frequency}});
    }
    return list;
}

class ProjectOutputs final : public QWidget {
public:
    explicit ProjectOutputs(bool uaefi) : specs_(projectOutputs(uaefi)) {
        auto *layout = new QVBoxLayout(this);
        interface_ = new QLabel(this);
        layout->addWidget(interface_);
        form_ = new QFormLayout;
        layout->addLayout(form_);
        layout->addStretch();
        layout->addWidget(new QLabel(tr("Saved with the project. ECU control pending firmware."),this));
        const auto pins = uaefi ? uaefiPins(1) : proteusPins(1);
        for (const auto &pin : pins) {
            if (pin.type != "ls" || !pin.signal.startsWith("LS") || pin.signal.contains("HOT")) continue;
            const auto contact = (uaefi ? QString("B%1") : QString("J102/%1")).arg(pin.number);
            pins_.insert(contact, pin.signal+" — "+contact);
        }
    }
    std::function<bool(const QString &)> reserved;
    QJsonObject state() const { return state_; }
    bool valid(const QJsonValue &value) const {
        if (value.isUndefined()) return true;
        if (!value.isObject()) return false;
        auto remaining = value.toObject();
        remaining.remove("hondaClt"); // Retired in projects saved after 0.1.3.326.
        QSet<QString> assigned;
        for (const auto &s : specs_) {
            if (!remaining.contains(s.key)) continue;
            auto entry = remaining.take(s.key);
            if (!entry.isObject()) return false;
            auto row = entry.toObject();
            auto contact = row.take("pin");
            if (!contact.isString()) return false;
            auto pin = contact.toString();
            if (!pin.isEmpty() && (!pins_.contains(pin) || assigned.contains(pin))) return false;
            assigned.insert(pin);
            for (const auto &f : s.fields) {
                auto v = row.take(f.name);
                if (!v.isDouble() || v.toDouble()!=v.toInt() || v.toInt()<f.minimum || v.toInt()>f.maximum) return false;
            }
            if (!row.isEmpty()) return false;
        }
        return remaining.isEmpty();
    }
    void restore(const QJsonObject &state) { state_ = state; state_.remove("hondaClt"); if (!current_.isEmpty()) open(current_); }
    void open(const QString &key) {
        for (const auto &s : specs_) {
            if (s.key != key) continue;
            current_ = key;
            while (form_->rowCount()) form_->removeRow(0);
            interface_->setText(s.interface);
            auto row = state_.value(key).toObject();
            auto *pin = new QComboBox(this);
            pin->setObjectName("projectOutputPin");
            pin->addItem(tr("No pin selected"),QString());
            const auto current = row.value("pin").toString();
            for (auto it=pins_.cbegin(); it!=pins_.cend(); ++it) {
                bool used = reserved && reserved(it.key());
                for (auto other=state_.begin(); other!=state_.end(); ++other)
                    if (other.key()!=key && other.value().toObject()["pin"]==it.key()) used=true;
                if (!used || current==it.key()) pin->addItem(it.value(),it.key());
            }
            pin->setCurrentIndex(qMax(0,pin->findData(current)));
            form_->addRow(tr("ECU output"),pin);
            QList<QSpinBox*> editors;
            for (const auto &f : s.fields) {
                auto *spin = new QSpinBox(this);
                spin->setRange(f.minimum,f.maximum);
                spin->setValue(row.value(f.name).toInt(f.initial));
                if (!f.unit.isEmpty()) spin->setSuffix(" "+f.unit);
                form_->addRow(f.name,spin);
                editors.append(spin);
            }
            const auto save = [this,s,pin,editors] {
                QJsonObject row{{"pin",pin->currentData().toString()}};
                bool changed = !row["pin"].toString().isEmpty();
                for (int i=0;i<editors.size();++i) {
                    row[s.fields[i].name]=editors[i]->value();
                    changed |= editors[i]->value()!=s.fields[i].initial;
                }
                if (changed) state_[s.key]=row; else state_.remove(s.key);
            };
            connect(pin,&QComboBox::currentIndexChanged,this,save);
            for(auto *spin:editors) connect(spin,&QSpinBox::valueChanged,this,save);
            return;
        }
    }
private:
    QList<ProjectOutput> specs_;
    QMap<QString,QString> pins_;
    QJsonObject state_;
    QString current_;
    QLabel *interface_;
    QFormLayout *form_;
};
}
